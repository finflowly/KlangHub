using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace KlangHub.Application
{
    public class TaskToCancel
    {
        public Task Task { get; set; } = null!;
        public CancellationTokenSource TokenSource { get; set; } = null!;
    }

    public class TasksToCancel
    {
        private readonly List<TaskToCancel> taskList = new List<TaskToCancel>();
        private volatile bool IsDisposed = false;

        public void Add(Action action, CancellationTokenSource? cancellationTokenSource = null)
        {
            if (action == null || IsDisposed)
                return;

            lock(taskList)
            {
                if (cancellationTokenSource == null)
                {
                    cancellationTokenSource = new CancellationTokenSource();
                }

                var task = Task.Factory.StartNew(action, cancellationTokenSource.Token,
                    TaskCreationOptions.LongRunning, TaskScheduler.Default);
                taskList.Add(new TaskToCancel { Task = task, TokenSource = cancellationTokenSource });

                taskList.RemoveAll(x => x?.Task == null || x.Task.IsCompleted);
            }
        }

        public void Dispose()
        {
            IsDisposed = true;
            lock(taskList)
            {
                foreach (var item in taskList)
                {
                    if (item.Task != null)
                    {
                        if (!item.Task.IsCompleted)
                        {
                            item.TokenSource.Cancel();
                            item.TokenSource.Dispose();
                            if (item.Task.Status == TaskStatus.RanToCompletion
                                || item.Task.Status == TaskStatus.Canceled
                                || item.Task.Status == TaskStatus.Faulted)
                            {
                                item.Task.Dispose();
                            }
                        }
                    }
                }
                taskList.RemoveAll(x => x?.Task == null || x.Task.IsCompleted);
            }
            Task[] stillRunning;
            lock (taskList)
            {
                stillRunning = taskList.Select(x => x.Task).Where(t => t != null).ToArray();
            }

            try
            {
                Task.WaitAll(stillRunning, 4000);
            }
            catch (AggregateException)
            {
            }

            lock (taskList)
            {
                taskList.RemoveAll(x => x?.Task == null || x.Task.IsCompleted);
            }
        }
    }
}
