using KlangHub.Core.Models;
﻿using System;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using KlangHub.Discover;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Collections.Generic;
using System.Threading;
using KlangHub.Communication.Interfaces;
using KlangHub.ProtocolBuffer;

namespace KlangHub.Communication
{
    public class DeviceConnection : IDeviceConnection, IDisposable
    {
        private Func<string> getHost = null!;
        private Func<int> getPort = null!;
        private Action<DeviceState, string> setDeviceState = null!;
        private Action<CastMessage> onReceiveMessage = null!;
        private Action<Action> startTask = null!;
        private readonly ILogger logger;
        private readonly IDeviceReceiveBuffer deviceReceiveBuffer;
        private const int bufferSize = 2048;
        private TcpClient? tcpClient;
        private SslStream sslStream = null!;
        private byte[]? receiveBuffer;
        private volatile DeviceConnectionState state;
        private IAsyncResult currentAsyncResult = null!;
        private volatile bool IsDisposed = false;

        private readonly object sendGate = new object();
        private readonly Queue<byte[]> pendingSends = new Queue<byte[]>();

        private const int MostPendingSends = 64;

        public DeviceConnection(ILogger loggerIn)
        {
            logger = loggerIn;
            deviceReceiveBuffer = new DeviceReceiveBuffer();
            deviceReceiveBuffer.SetCallback(OnReceiveMessage);
        }

        private void Connect()
        {
            if (tcpClient != null && tcpClient.Client != null && tcpClient.Connected)
                return;

            Close();

            try
            {
                IsDisposed = false;
                var host = getHost();
                var port = getPort();

                BeginConnectTo(host, port);

                if (!currentAsyncResult.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(5), false))
                {
                    CloseConnection();
                    throw new TimeoutException();
                }
            }
            catch (Exception ex)
            {
                try
                {
                    state = DeviceConnectionState.Error;
                    setDeviceState?.Invoke(DeviceState.ConnectError, null!);
                    var host = getHost?.Invoke();
                    logger.Log($"ex [{host}]: Connect {ex.Message}");
                    CloseConnection();
                }
                catch (Exception innerEx)
                {
                    logger.Log($"ex: Connect (while handling a failure) {innerEx.Message}");
                }
            }
        }

        private void BeginConnectTo(string host, int port)
        {
            if (IPAddress.TryParse(host, out var address))
            {
                if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0 && !address.IsIPv6LinkLocal)
                    address = new IPAddress(address.GetAddressBytes());

                tcpClient = new TcpClient(address.AddressFamily);
                tcpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                currentAsyncResult = tcpClient.BeginConnect(address, port, new AsyncCallback(ConnectCallback), tcpClient);
            }
            else
            {
                tcpClient = new TcpClient();
                tcpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                currentAsyncResult = tcpClient.BeginConnect(host, port, new AsyncCallback(ConnectCallback), tcpClient);
            }
        }

        private void Close()
        {
            if (tcpClient == null || tcpClient.Client == null || !tcpClient.Connected)
                return;

            try
            {
                if (state != DeviceConnectionState.Connecting)
                {
                    CloseConnection();
                }
            }
            catch (Exception ex)
            {
                logger.Log($"ex: Close {ex.Message}");
            }
        }

        private void ConnectCallback(IAsyncResult ar)
        {
            if (tcpClient == null || tcpClient.Client == null)
                return;

            try
            {
                if (ar == currentAsyncResult)
                {
                    tcpClient.EndConnect(ar);
                    sslStream = new SslStream(tcpClient.GetStream(), false, new RemoteCertificateValidationCallback(DontValidateServerCertificate), null);
                    var host = getHost?.Invoke();
                    sslStream.AuthenticateAsClient(Ipv4Recovery.Normalize(host), new X509CertificateCollection(), SslProtocols.Tls12, true);
                    state = DeviceConnectionState.Connected;
                    StartReceive();
                    DoSendMessage();
                }
            }
            catch (Exception ex)
            {
                try
                {
                    state = DeviceConnectionState.Error;
                    setDeviceState?.Invoke(DeviceState.ConnectError, null!);
                    var host = getHost?.Invoke();
                    logger.Log($"ex [{host}]: ConnectCallback {ex.Message}");
                    CloseConnection();
                }
                catch (Exception innerEx)
                {
                    logger.Log($"ex: ConnectCallback (while handling a failure) {innerEx.Message}");
                }
            }
        }

        public bool IsConnected()
        {
            return state.Equals(DeviceConnectionState.Connected);
        }

        public void SendMessage(byte[] send)
        {
            if (send == null || send.Length == 0)
                return;

            startTask(() => {
                lock (sendGate)
                {
                    if (pendingSends.Count >= MostPendingSends)
                        pendingSends.Dequeue();
                    pendingSends.Enqueue(send);
                }

                if (tcpClient != null &&
                    tcpClient.Client != null &&
                    tcpClient.Connected &&
                    state == DeviceConnectionState.Connected)
                {
                    DoSendMessage();
                }
                else
                {
                    if (state != DeviceConnectionState.Connecting)
                    {
                        state = DeviceConnectionState.Connecting;
                        Connect();
                    }
                }
            });
        }

        private void DoSendMessage()
        {
            if (tcpClient == null || tcpClient.Client == null || !tcpClient.Connected)
                return;

            lock (sendGate)
            {
                while (pendingSends.Count > 0)
                {
                    if (state != DeviceConnectionState.Connected || IsDisposed)
                        return;

                    var message = pendingSends.Dequeue();
                    try
                    {
                        sslStream.Write(message);
                        sslStream.Flush();
                    }
                    catch (Exception ex)
                    {
                        logger.Log($"ex [{SafeHost()}]: DoSendMessage {ex.Message}");
                        CloseConnection();
                        return;
                    }
                }
            }
        }

        private string SafeHost()
        {
            try { return getHost?.Invoke() ?? "?"; }
            catch (Exception) { return "?"; }
        }

        private void StartReceive()
        {
            if (IsDisposed)
                return;

            try
            {
                receiveBuffer = new byte[bufferSize];
                sslStream.BeginRead(receiveBuffer, 0, receiveBuffer.Length, DataReceived, sslStream);
            }
            catch (Exception ex)
            {
                logger.Log($"ex [{SafeHost()}]: StartReceive {ex.Message}");
                CloseConnection();
            }
        }

        private void DataReceived(IAsyncResult ar)
        {
            if (ar == null || deviceReceiveBuffer == null || receiveBuffer == null || IsDisposed)
                return;

            SslStream stream = (SslStream)ar.AsyncState!;
            if (!ReferenceEquals(stream, sslStream))
                return;

            int byteCount = -1;
            try
            {
                byteCount = stream.EndRead(ar);
            }
            catch (Exception ex)
            {
                logger.Log($"ex [{SafeHost()}]: DataReceived {ex.Message}");
                CloseConnection();
                return;
            }
            if (byteCount == 0)
            {
                logger.Log($"in [{SafeHost()}]: the device closed the connection.");
                state = DeviceConnectionState.Disconnected;
                setDeviceState?.Invoke(DeviceState.Closed, null!);
                CloseConnection();
                return;
            }

            if (byteCount > 0)
                deviceReceiveBuffer.OnReceive(receiveBuffer.Take(byteCount).ToArray());

            StartReceive();
        }

        private void OnReceiveMessage(CastMessage castMessage)
        {
            if (IsDisposed)
                return;

            onReceiveMessage?.Invoke(castMessage);
        }

        private void CloseConnection()
        {
            Dispose(true);
        }

        public void Dispose()
        {
            Dispose(true);
        }

        protected virtual void Dispose(bool cleanupAll)
        {
            IsDisposed = true;
            try
            {
                tcpClient?.Close();
                sslStream?.Close();
                sslStream?.Dispose();
            }
            catch (Exception ex)
            {
                logger.Log($"ex: Dispose {ex.Message}");
            }
        }

        private bool DontValidateServerCertificate(object? sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors sslPolicyErrors)
        {
            return true;
        }

        public void SetCallback(Func<string> getHostIn, Func<int> getPortIn, Action<DeviceState, string> setDeviceStateIn, Action<CastMessage> onReceiveMessageIn, Action<Action> startTaskIn)
        {
            getHost = getHostIn;
            getPort = getPortIn;
            setDeviceState = setDeviceStateIn;
            onReceiveMessage = onReceiveMessageIn;
            startTask = startTaskIn;
        }

        public void ReConnect()
        {
            state = DeviceConnectionState.Disconnected;
            Dispose(true);
            Connect();
        }
    }
}
