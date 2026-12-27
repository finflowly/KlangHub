using System.Net;

namespace KlangHub.Core.Models
{
    public class NetworkAdapter
    {
        public IPAddress? IPAddress { get; set; }
        public bool IsEthernet { get; set; }
    }
}
