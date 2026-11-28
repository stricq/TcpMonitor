using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using System.Windows.Threading;

using Str.Common.Core;
using Str.Common.Extensions;
using Str.Common.Messages;

using Str.MvvmCommon.Contracts;

using TcpMonitor.Domain.Contracts;
using TcpMonitor.Domain.Models;

using TcpMonitor.Wpf.Extensions;
using TcpMonitor.Wpf.Mappings;
using TcpMonitor.Wpf.ViewEntities;
using TcpMonitor.Wpf.ViewModels;


namespace TcpMonitor.Wpf.Controllers;


[SuppressMessage("ReSharper", "UnusedType.Global", Justification = "Dependency Injection by Convention.")]
public sealed class ConnectionsController : IController, IMessageReceiver {

    #region Private Fields

    private bool shutdown;

    private readonly TimeSpan highlightLagTime = TimeSpan.FromSeconds(1);
    private readonly TimeSpan    closedLagTime = TimeSpan.FromSeconds(1);

    private readonly LockingList<DomainConnection> connections;
    private readonly LockingList<DomainConnection> packets;

    private readonly ConcurrentQueue<DomainPacket> pendingPackets = [];

    private readonly DispatcherTimer displayTimer;
    private readonly DispatcherTimer  memoryTimer;

    private readonly ConnectionsViewModel viewModel;

    private readonly ConnectionViewEntityComparer comparer;

    private readonly IMessenger messenger;

    private readonly IConnectionsService connectionService;
    private readonly ICapturePackets     capturePackets;

    #endregion Private Fields

    #region Constructor

    public ConnectionsController(ConnectionsViewModel viewModel, IMessenger messenger, IConnectionsService connectionService, ICapturePackets capturePackets) {
        this.viewModel = viewModel;

        this.viewModel.Connections = [];

        this.messenger = messenger;

        this.connectionService = connectionService;
        this.capturePackets    = capturePackets;

        connections = [];
        packets     = [];

        displayTimer = new DispatcherTimer();
         memoryTimer = new DispatcherTimer();

        comparer = new ConnectionViewEntityComparer();
    }

    #endregion Constructor

    #region IController Implementation

    public int InitializePriority => 100;

    public Task InitializeAsync() {
        displayTimer.Tick    += OnDisplayTimerTick;
        displayTimer.Interval = TimeSpan.FromMilliseconds(10);

        displayTimer.Start();

        memoryTimer.Tick    += OnMemoryTimerTick;
        memoryTimer.Interval = TimeSpan.FromSeconds(1);

        memoryTimer.Start();

        RegisterMessages();

        return Task.CompletedTask;
    }

    #endregion IController Implementation

    #region Messages

    private void RegisterMessages() {
        messenger.Register<ApplicationLoadedMessage>(this, OnApplicationLoadedAsync);

        messenger.Register<ApplicationClosingMessage>(this, OnApplicationClosingAsync);
    }

    private Task OnApplicationLoadedAsync(ApplicationLoadedMessage message) {
        Task.Run(() => capturePackets.RegisterPacketCaptureAsync(OnPacketCaptured, OnDeviceMessage)).FireAndForget();

        return Task.CompletedTask;
    }

    private async Task OnApplicationClosingAsync(ApplicationClosingMessage message) {
        shutdown = true;

        memoryTimer.Stop();

        Task delay = Task.Delay(15);

        capturePackets.UnregisterPacketCapture();

        await delay.Fire();
    }

    #endregion Messages

    #region Private Methods

    private void OnPacketCaptured(DomainPacket packet) {
        pendingPackets.Enqueue(packet);
    }

    private void DrainCapturedPackets() {
        viewModel.PacketQueue = pendingPackets.Count;

        while(pendingPackets.TryDequeue(out DomainPacket? packet)) {
            List<ConnectionViewEntity> locals = [.. viewModel.Connections.Where(c => c.Key == packet.Key1)];

            locals.ForEach(local => {
                local.PacketsSent = (local.PacketsSent ?? 0) + 1;
                local.BytesSent   = (local.BytesSent   ?? 0) + packet.Bytes;

                local.HasData  = true;
                local.IsNew    = false;
                local.IsClosed = false;

                local.LastChange = DateTime.Now;
            });

            List<ConnectionViewEntity> remotes = [.. viewModel.Connections.Where(c => c.Key == packet.Key2)];

            remotes.ForEach(remote => {
                remote.PacketsReceived = (remote.PacketsReceived ?? 0) + 1;
                remote.BytesReceived   = (remote.BytesReceived   ?? 0) + packet.Bytes;

                remote.HasData  = true;
                remote.IsNew    = false;
                remote.IsClosed = false;

                remote.LastChange = DateTime.Now;
            });

            if (locals.Count != 0 || remotes.Count != 0) continue;

            viewModel.DroppedPackets++;

            if (!viewModel.ViewDropped) continue;

            bool exists = packets.Any(p => packet.Key1 == p.Key || packet.Key2 == p.Key);

            if (exists) continue;

            if (packets.Any(p => packet.Key1 == p.Key || packet.Key2 == p.Key)) continue;

            bool isSourceLocal      = connectionService.IsLocalAddress(packet.SourceEndPoint);
            bool isDestinationLocal = connectionService.IsLocalAddress(packet.DestinationEndPoint);

            DomainConnection connection = MapFromDomainPacket.ToDomainConnection(packet);

            if ((isSourceLocal && isDestinationLocal) || isSourceLocal) {
                connection.Key = packet.Key1;

                connection.LocalEndPoint  = packet.SourceEndPoint;
                connection.RemoteEndPoint = packet.DestinationEndPoint;
            }
            else {
                connection.Key = packet.Key2;

                connection.LocalEndPoint  = packet.DestinationEndPoint;
                connection.RemoteEndPoint = packet.SourceEndPoint;
            }

            packets.Add(connection);
        }
    }

    private static void OnDeviceMessage(DomainDeviceError deviceMessage) { }

    private async Task LoadConnectionsAsync() {
        Stopwatch watch = Stopwatch.StartNew();

        List<DomainConnection> incoming = await connectionService.GetConnectionsAsync().Fire();

        if (!viewModel.ViewPidZero) incoming.Where(c => c.Pid == 0).ToList().ForEach(c => incoming.Remove(c));

        if (viewModel.ViewDropped) {
            packets.Where(p => p.Pid != -1).ToList().ForEach(p => { packets.Remove(p); });

            incoming.AddRange(packets);
        }

        var mods = (from row1 in incoming
                    join row2 in connections on row1.Key equals row2.Key
                  select new { Mod = row1, Match = row2 }).ToList();

        mods.ForEach(set => MapFromDomainConnection.ToDomainConnection(set.Mod, set.Match));

        List<DomainConnection> adds = [
            .. from row1 in incoming
               join row2 in connections on row1.Key equals row2.Key into collGroup
               from sub in collGroup.DefaultIfEmpty()
              where sub == null
             select row1
        ];

        adds.ForEach(add => add.ResolveHostNamesAsync(connectionService).FireAndForget());

        connections.AddRange(adds);

        List<DomainConnection> dels = [
            .. from row1 in connections
               join row2 in incoming on row1.Key equals row2.Key into collGroup
               from sub in collGroup.DefaultIfEmpty()
              where sub == null
             select row1
        ];

        dels.ForEach(del => connections.Remove(del));

        watch.Stop();

        viewModel.ConnectionsPass = watch.ElapsedMilliseconds;
    }

    private void OnDisplayTimerTick(object? sender, EventArgs args) {
        displayTimer.Stop();

        LoadConnectionsAsync().FireAndWait();

        DrainCapturedPackets();

        Stopwatch watch = Stopwatch.StartNew();

        DateTime now = DateTime.Now;

        viewModel.Connections.Where(c => now - c.LastChange > highlightLagTime).ForEach(c => {
            c.IsNew      = false;
            c.HasChanged = false;
            c.HasData    = false;
        });

        List<ConnectionViewEntity> closed = [.. viewModel.Connections.Where(c => now - c.LastChange > closedLagTime && c.IsClosed)];

        closed.ForEach(c => viewModel.Connections.Remove(c));

        var mods = (from row1 in connections
                    join row2 in viewModel.Connections on row1.Key equals row2.Key
                  select new { Mod = row1, Match = row2 }).ToList();

        mods.ForEach(set => {
            if (set.Mod.Pid > 0 && set.Match.Pid > 0 && set.Mod.Pid != set.Match.Pid) return;
            //
            // ReSharper disable once InvertIf
            //
            if ((set.Mod.Pid > 0 && set.Match.Pid < 1) || set.Mod.ProcessName != set.Match.ProcessName || set.Mod.State != set.Match.State || set.Mod.LocalHostName != set.Match.LocalHostName || set.Mod.RemoteHostName != set.Match.RemoteHostName) {
                set.Match.HasChanged = set.Mod.State != set.Match.State;

                MapFromDomainConnection.ToConnectionViewEntity(set.Mod, set.Match);
            }
        });

        List<DomainConnection> adds = [
            .. from row1 in connections
               join row2 in viewModel.Connections on row1.Key equals row2.Key into collGroup
               from sub in collGroup.DefaultIfEmpty()
              where sub == null
             select row1
        ];

        List<ConnectionViewEntity> added = MapFromDomainConnection.ToConnectionViewEntity(adds.Where(add => !String.IsNullOrEmpty(add.ProcessName)));

        added.ForEach(add => add.IsNew = true);

        viewModel.Connections.OrderedMerge(added.OrderBy(add => add, comparer));

        List<ConnectionViewEntity> dels = [
            .. from row1 in viewModel.Connections
               join row2 in connections on row1.Key equals row2.Key into collGroup
               from sub in collGroup.DefaultIfEmpty()
              where sub == null
                 && !row1.IsClosed
             select row1
        ];

        dels.ForEach(del => { del.IsClosed = true; del.LastChange = DateTime.Now; });

        viewModel.Connections.Sort(comparer);

        if (viewModel.IsFiltered && !String.IsNullOrEmpty(viewModel.ConnectionFilter)) {
            try {
                Regex regex = new(viewModel.ConnectionFilter, RegexOptions.IgnoreCase | RegexOptions.Multiline);

                viewModel.Connections.ForEach(c => c.IsVisible = regex.IsMatch(c.ToString()));
            }
            catch(ArgumentException) { }
        }
        else viewModel.Connections.ForEach(c => c.IsVisible = true);

        if (viewModel.IsEstablished) viewModel.Connections.Where(c => c.IsVisible).ForEach(c => c.IsVisible = c.State == "Established" || (c.ConnectionType!.StartsWith("UDP") && (c.BytesSent > 0 || c.BytesReceived > 0)));

        watch.Stop();

        viewModel.UiPass = watch.ElapsedMilliseconds;

        if (!shutdown) displayTimer.Start();
    }

    private void OnMemoryTimerTick(object? sender, EventArgs args) {
        viewModel.TcpConnections = viewModel.Connections.Count(c => c.IsVisible && c.ConnectionType!.StartsWith("TCP"));
        viewModel.UdpConnections = viewModel.Connections.Count(c => c.IsVisible && c.ConnectionType!.StartsWith("UDP"));

        using Process process = Process.GetCurrentProcess();

        viewModel.Memory = process.WorkingSet64 / 1024.0 / 1024.0;
    }

    #endregion Private Methods

}
