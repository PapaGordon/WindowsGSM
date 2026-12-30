using System;
using System.Linq;
using WindowsGSM.Functions;
using static WindowsGSM.MainWindow;

namespace WindowsGSM.Core
{
    // A setting of a server that is on or off, in WindowsGSM.cfg and while WindowsGSM runs
    public class ServerSwitch
    {
        public delegate ref bool Live(ServerMetadata metadata);

        public readonly string Setting;
        public readonly Func<ServerConfig, bool> Saved;
        public readonly Live Value;

        private ServerSwitch(string setting, Func<ServerConfig, bool> saved, Live value)
        {
            Setting = setting;
            Saved = saved;
            Value = value;
        }

        public static readonly ServerSwitch[] All =
        {
            new ServerSwitch(ServerConfig.SettingName.AutoRestart, config => config.AutoRestart, metadata => ref metadata.AutoRestart),
            new ServerSwitch(ServerConfig.SettingName.AutoStart, config => config.AutoStart, metadata => ref metadata.AutoStart),
            new ServerSwitch(ServerConfig.SettingName.AutoUpdate, config => config.AutoUpdate, metadata => ref metadata.AutoUpdate),
            new ServerSwitch(ServerConfig.SettingName.UpdateOnStart, config => config.UpdateOnStart, metadata => ref metadata.UpdateOnStart),
            new ServerSwitch(ServerConfig.SettingName.BackupOnStart, config => config.BackupOnStart, metadata => ref metadata.BackupOnStart),
            new ServerSwitch(ServerConfig.SettingName.RestartOnHang, config => config.RestartOnHang, metadata => ref metadata.RestartOnHang),
            new ServerSwitch(ServerConfig.SettingName.WarnPlayers, config => config.WarnPlayers, metadata => ref metadata.WarnPlayers),
            new ServerSwitch(ServerConfig.SettingName.AutoFirewall, config => config.AutoFirewall, metadata => ref metadata.AutoFirewall),
            new ServerSwitch(ServerConfig.SettingName.DiscordAlert, config => config.DiscordAlert, metadata => ref metadata.DiscordAlert),
            new ServerSwitch(ServerConfig.SettingName.AutoStartAlert, config => config.AutoStartAlert, metadata => ref metadata.AutoStartAlert),
            new ServerSwitch(ServerConfig.SettingName.AutoRestartAlert, config => config.AutoRestartAlert, metadata => ref metadata.AutoRestartAlert),
            new ServerSwitch(ServerConfig.SettingName.AutoUpdateAlert, config => config.AutoUpdateAlert, metadata => ref metadata.AutoUpdateAlert),
            new ServerSwitch(ServerConfig.SettingName.RestartCrontabAlert, config => config.RestartCrontabAlert, metadata => ref metadata.RestartCrontabAlert),
            new ServerSwitch(ServerConfig.SettingName.CrashAlert, config => config.CrashAlert, metadata => ref metadata.CrashAlert),
            new ServerSwitch(ServerConfig.SettingName.AutoIpUpdateAlert, config => config.AutoIpUpdate, metadata => ref metadata.AutoIpUpdateAlert),
            new ServerSwitch(ServerConfig.SettingName.SkipUserSetup, config => config.SkipUserSetup, metadata => ref metadata.SkipUserSetup),
            new ServerSwitch(ServerConfig.SettingName.SendJoinCodeAlert, config => config.SendJoinCodeAlert, metadata => ref metadata.SendJoinCodeAlert),
            new ServerSwitch(ServerConfig.SettingName.RestartCrontab, config => config.RestartCrontab, metadata => ref metadata.RestartCrontab),
            new ServerSwitch(ServerConfig.SettingName.EmbedConsole, config => config.EmbedConsole, metadata => ref metadata.EmbedConsole),
            new ServerSwitch(ServerConfig.SettingName.ShowConsole, config => config.ShowConsole, metadata => ref metadata.ShowConsole),
            new ServerSwitch(ServerConfig.SettingName.AutoScroll, config => config.AutoScroll, metadata => ref metadata.AutoScroll),
            new ServerSwitch(ServerConfig.SettingName.ConsoleDebug, config => config.ConsoleDebug, metadata => ref metadata.ConsoleDebug),
        };

        public static ServerSwitch Find(string setting) => All.First(s => s.Setting == setting);

        // For now and for the next start of WindowsGSM
        public void Set(string serverId, bool on)
        {
            Value(ServerCore.Metadata(serverId)) = on;
            ServerConfig.SetSetting(serverId, Setting, on ? "1" : "0");
        }
    }
}
