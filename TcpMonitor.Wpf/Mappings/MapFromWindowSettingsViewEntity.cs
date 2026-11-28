using TcpMonitor.Domain.Models;

using TcpMonitor.Wpf.ViewEntities;


namespace TcpMonitor.Wpf.Mappings;


public static class MapFromWindowSettingsViewEntity {

    public static DomainWindowSettings ToDomainWindowSettings(WindowSettingsViewEntity? src) {
        if (src == null) return new DomainWindowSettings();

        return new DomainWindowSettings {
            WindowW = src.WindowW,
            WindowH = src.WindowH,
            WindowX = src.WindowX,
            WindowY = src.WindowY
        };
    }

}
