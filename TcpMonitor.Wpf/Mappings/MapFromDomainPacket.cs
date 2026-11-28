using TcpMonitor.Domain.Models;


namespace TcpMonitor.Wpf.Mappings;


public static class MapFromDomainPacket {

    public static DomainConnection ToDomainConnection(DomainPacket source) => new() {
        Pid            = -1,
        ProcessName    = "Unknown",
        ConnectionType = source.ConnectionType!,
        State          = source.ConnectionType == null ? String.Empty : source.ConnectionType.StartsWith("TCP") ? "Established" : "Listen",
        LocalHostName  = null!,
        RemoteHostName = null!
    };

}
