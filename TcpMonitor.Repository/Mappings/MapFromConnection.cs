using TcpMonitor.Domain.Models;

using TcpMonitor.Repository.Models;


namespace TcpMonitor.Repository.Mappings;


public static class MapFromConnection {

    public static List<DomainConnection> MapToDomainConnection(IEnumerable<Connection> src) => [.. src.Select(MapToDomainConnection)];

    private static DomainConnection MapToDomainConnection(Connection src) => new() {
        Key = src.ConnectionType.StartsWith("TCP") ? $"{src.ConnectionType}/{src.LocalEndPoint!.Address}/{src.LocalEndPoint.Port}/{src.RemoteEndPoint!.Address}/{src.RemoteEndPoint.Port}"
                                                   : $"{src.ConnectionType}/{src.LocalEndPoint!.Address}/{src.LocalEndPoint.Port}",

        Pid            = src.Pid,
        ProcessName    = src.ProcessName ?? String.Empty,
        ConnectionType = src.ConnectionType,
        State          = src.State ?? String.Empty,
        LocalEndPoint  = src.LocalEndPoint,
        RemoteEndPoint = src.RemoteEndPoint,
        LocalHostName  = String.Empty,
        RemoteHostName = String.Empty
    };

}
