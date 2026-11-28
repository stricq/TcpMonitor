using TcpMonitor.Domain.Models;

using TcpMonitor.Wpf.ViewEntities;


namespace TcpMonitor.Wpf.Mappings;


public static class MapFromDomainWindowSettings {

    public static WindowSettingsViewEntity ToWindowSettingsViewEntity(DomainWindowSettings src) {
        return new WindowSettingsViewEntity {
            WindowW = src.WindowW,
            WindowH = src.WindowH,
            WindowX = src.WindowX,
            WindowY = src.WindowY
        };
    }

}
