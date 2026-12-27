using System.Net;
using System.Net.Sockets;
using System.Text;
using Npgsql;

namespace AiSandBox.Heavy.IntegrationTests;

/// <summary>Where the connection of a save of points breaks.</summary>
public enum BreakAt
{
    /// <summary>Before the save: all connections are gone and the server cannot be reached.</summary>
    Start = 1,

    /// <summary>The statement that inserts the points does not arrive.</summary>
    Insert = 2,

    /// <summary>All statements have arrived, but not the commit.</summary>
    Commit = 3,

    /// <summary>The commit was done, but its answer does not arrive.</summary>
    Answer = 4,
}

/// <summary>
/// Stands between Host and PostgreSQL and breaks the connection at a chosen place of a save. The messages are not encrypted, so
/// the statements can be read in them.
/// </summary>
internal sealed class DatabaseProxy : IAsyncDisposable
{
    private const string InsertOfPoints = "INSERT INTO simulation.training_points";
    private const string Commit = "COMMIT";

    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly NpgsqlConnectionStringBuilder target;
    private readonly CancellationTokenSource stop = new();
    private readonly TaskCompletionSource broken = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock gate = new();
    private readonly List<TcpClient> clients = [];
    private readonly BreakAt place;
    private readonly int save;
    private readonly Task accepting;
    private int inserts;
    private bool isDown;

    /// <param name="connectionString">Of the real server.</param>
    /// <param name="place">Where the connection breaks, once.</param>
    /// <param name="save">Which save with points it is, from 1. With <see cref="BreakAt.Start"/> the test calls <see cref="Break"/>.</param>
    public DatabaseProxy(string connectionString, BreakAt place, int save)
    {
        (this.place, this.save) = (place, save);
        target = new NpgsqlConnectionStringBuilder(connectionString);
        listener.Start();
        ConnectionString = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Host = "127.0.0.1",
            Port = ((IPEndPoint)listener.LocalEndpoint).Port,
            SslMode = SslMode.Disable,
        }.ConnectionString;
        accepting = AcceptAsync();
    }

    /// <summary>For Host.</summary>
    public string ConnectionString { get; }

    /// <summary>Completes when the connection was broken.</summary>
    public Task Broken => broken.Task;

    /// <summary>All connections break, and new ones are refused until <see cref="Repair"/>.</summary>
    public void Break()
    {
        lock (gate)
        {
            isDown = true;
            foreach (var client in clients)
            {
                client.Close();
            }

            clients.Clear();
        }

        broken.TrySetResult();
    }

    public void Repair()
    {
        lock (gate)
        {
            isDown = false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await stop.CancelAsync();
        Break();
        listener.Stop();
        await accepting.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        listener.Dispose();
        stop.Dispose();
    }

    private async Task AcceptAsync()
    {
        while (true)
        {
            var client = await listener.AcceptTcpClientAsync(stop.Token);
            _ = ServeAsync(client);
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using var server = new TcpClient();
        using (client)
        {
            lock (gate)
            {
                if (isDown)
                {
                    return;
                }

                clients.Add(client);
                clients.Add(server);
            }

            try
            {
                await server.ConnectAsync(target.Host!, target.Port, stop.Token);
                var connection = new Connection();
                await Task.WhenAny(
                    SendToServerAsync(client.GetStream(), server.GetStream(), connection),
                    SendToHostAsync(server.GetStream(), client.GetStream(), connection));
            }
            catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
            }
        }
    }

    private async Task SendToServerAsync(NetworkStream host, NetworkStream server, Connection connection)
    {
        var buffer = new byte[64 * 1024];

        // The end of what was read before: a statement can be cut in two.
        var rest = "";
        while (await host.ReadAsync(buffer, stop.Token) is var count and > 0)
        {
            var text = rest + Encoding.ASCII.GetString(buffer, 0, count);
            if (place != BreakAt.Start && !connection.HasPoints && text.Contains(InsertOfPoints, StringComparison.Ordinal))
            {
                connection.HasPoints = Interlocked.Increment(ref inserts) == save;
                if (connection.HasPoints && place == BreakAt.Insert)
                {
                    Break();
                    return;
                }

                text = text[(text.LastIndexOf(InsertOfPoints, StringComparison.Ordinal) + InsertOfPoints.Length)..];
            }

            if (connection.HasPoints && text.Contains(Commit, StringComparison.Ordinal))
            {
                if (place == BreakAt.Commit)
                {
                    Break();
                    return;
                }

                connection.DropsAnswer = true;
            }

            rest = text[^Math.Min(text.Length, InsertOfPoints.Length - 1)..];
            await server.WriteAsync(buffer.AsMemory(0, count), stop.Token);
        }
    }

    private async Task SendToHostAsync(NetworkStream server, NetworkStream host, Connection connection)
    {
        var buffer = new byte[64 * 1024];
        while (await server.ReadAsync(buffer, stop.Token) is var count and > 0)
        {
            // The server answers a commit when it is done. An earlier answer of the same connection has no such text.
            if (connection.DropsAnswer
                && Encoding.ASCII.GetString(buffer, 0, count).Contains(Commit, StringComparison.Ordinal))
            {
                Break();
                return;
            }

            await host.WriteAsync(buffer.AsMemory(0, count), stop.Token);
        }
    }

    private sealed class Connection
    {
        public volatile bool HasPoints;
        public volatile bool DropsAnswer;
    }
}
