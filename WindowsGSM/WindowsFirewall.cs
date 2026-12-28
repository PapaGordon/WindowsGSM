// Made by PapaGordon
using NetFwTypeLib;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace WindowsGSM
{
    partial class WindowsFirewall
    {
        private readonly string Name;
        private readonly string Path;
        public string Error { get; private set; }

        public WindowsFirewall(string name, string path)
        {
            Name = name;
            Path = path;
        }

        public async Task<bool> SetEnabled(bool enabled)
        {
            return await Task.Run(() =>
            {
                Error = null;
                try
                {
                    var netFwMgr = (INetFwMgr)Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwMgr"));
                    var applications = netFwMgr.LocalPolicy.CurrentProfile.AuthorizedApplications;
                    bool found = false;

                    foreach (INetFwAuthorizedApplication application in applications)
                    {
                        if (!string.Equals(application.ProcessImageFileName, Path, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (enabled)
                        {
                            if (!application.Enabled)
                            {
                                application.Enabled = true;
                            }
                        }
                        else
                        {
                            applications.Remove(application.ProcessImageFileName);
                        }

                        found = true;
                        break;
                    }

                    if (enabled && !found)
                    {
                        var app = (INetFwAuthorizedApplication)Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwAuthorizedApplication"));
                        app.Name = Name;
                        app.ProcessImageFileName = Path;
                        app.Enabled = true;
                        applications.Add(app);
                    }

                    netFwMgr = (INetFwMgr)Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwMgr"));
                    foreach (INetFwAuthorizedApplication application in netFwMgr.LocalPolicy.CurrentProfile.AuthorizedApplications)
                    {
                        if (string.Equals(application.ProcessImageFileName, Path, StringComparison.OrdinalIgnoreCase))
                        {
                            if (enabled && application.Enabled)
                            {
                                return true;
                            }

                            Error = "The automatic firewall rule could not be changed.";
                            return false;
                        }
                    }

                    if (!enabled) { return true; }
                    Error = "The automatic firewall rule could not be enabled.";
                    return false;
                }
                catch (Exception ex)
                {
                    Error = ex.Message;
                    return false;
                }
            });
        }

        public void RemoveRule()
        {
            try
            {
                INetFwMgr netFwMgr = (INetFwMgr)Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwMgr"));
                netFwMgr.LocalPolicy.CurrentProfile.AuthorizedApplications.Remove(Path);
            }
            catch
            {
                // ignore
            }
        }

        //Remove the firewall rule by similar path
        public async void RemoveRuleEx()
        {
            await Task.Run(() =>
            {
                try
                {
                    INetFwMgr netFwMgr = (INetFwMgr)Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwMgr"));

                    var applications = netFwMgr.LocalPolicy.CurrentProfile.AuthorizedApplications;

                    // With the backslash, so "servers\1" does not also match "servers\10"
                    string folder = Path.TrimEnd('\\') + "\\";
                    var found = new List<string>();
                    foreach (INetFwAuthorizedApplication app in applications)
                    {
                        if (app.ProcessImageFileName.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
                        {
                            found.Add(app.ProcessImageFileName);
                        }
                    }

                    found.ForEach(file => applications.Remove(file));
                }
                catch
                {
                    // ignore
                }
            });
        }
    }
}
