using TcpMonitor.Domain.Models;

using TcpMonitor.Wpf.ViewEntities;


namespace TcpMonitor.Wpf.Mappings;


public static class MapFromDomainConnection {

    public static ConnectionViewEntity ToConnectionViewEntity(DomainConnection src) {
        ConnectionViewEntity destination = new() { Key = src.Key! };

        return ToConnectionViewEntity(src, destination);
    }

    public static List<ConnectionViewEntity> ToConnectionViewEntity(IEnumerable<DomainConnection> src) {
        return [.. src.Select(ToConnectionViewEntity)];
    }

    public static ConnectionViewEntity ToConnectionViewEntity(DomainConnection src, ConnectionViewEntity dst) {
        dst.IsVisible       = true;
        dst.Pid             = src.Pid;
        dst.ProcessName     = src.ProcessName;
        dst.ConnectionType  = src.ConnectionType;
        dst.State           = src.State;
        dst.LocalAddress    = src.LocalEndPoint?.Address.ToString();
        dst.LocalHostName   = src.LocalHostName;
        dst.LocalPort       = src.LocalEndPoint?.Port ?? 0;
        dst.RemoteAddress   = src.RemoteEndPoint?.Address.ToString();
        dst.RemoteHostName  = src.RemoteHostName;
        dst.RemotePort      = src.RemoteEndPoint?.Port ?? 0;
        dst.LastChange      = DateTime.Now;

        return dst;
    }

    public static DomainConnection ToDomainConnection(DomainConnection src, DomainConnection dst) {
        dst.State = src.State;

        if (dst.Pid != 0 || src.Pid == 0) return dst;

        dst.Pid         = src.Pid;
        dst.ProcessName = src.ProcessName;

        return dst;
    }

}
