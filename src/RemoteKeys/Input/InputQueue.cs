// File: src/RemoteKeys/Input/InputQueue.cs
using System.Threading.Channels;

namespace RemoteKeys.Input;

// 入力の待ち行列。専用のスレッド1本が、届いた順に1件ずつ実行する
public sealed class InputQueue
{
    private readonly Channel<Action> _channel =
        Channel.CreateUnbounded<Action>(new UnboundedChannelOptions { SingleReader = true });

    private readonly Thread _worker;

    public InputQueue()
    {
        _worker = new Thread(Run) { IsBackground = true, Name = "InputQueue" };
        _worker.Start();
    }

    public void Enqueue(Action action)
    {
        _channel.Writer.TryWrite(action);
    }

    public void CompleteAndWait(TimeSpan timeout)
    {
        _channel.Writer.TryComplete();
        _worker.Join(timeout);
    }

    private void Run()
    {
        var reader = _channel.Reader;
        while (reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
        {
            while (reader.TryRead(out var action))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    // キーの内容は記録しない
                    Console.Error.WriteLine($"Input error: {ex.Message}");
                }
            }
        }
    }
}