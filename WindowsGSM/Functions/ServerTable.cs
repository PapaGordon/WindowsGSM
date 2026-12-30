using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using WindowsGSM.GameServer.Query;

namespace WindowsGSM.Functions
{
    /// <summary>One row of the server list. The list updates itself when a value changes.</summary>
    public class ServerTable : INotifyPropertyChanged
    {
        private string _pid, _status, _name, _maxplayers, _uptime;
        private int _errors;

        public event PropertyChangedEventHandler PropertyChanged;

        public string ID { get; set; }
        public string PID { get => _pid; set => Set(ref _pid, value); }
        public string Game { get; set; }
        public string Icon { get; set; }
        public string Status { get => _status; set { if (Set(ref _status, value)) { Changed(nameof(PlayersText)); } } }
        public string Name { get => _name; set => Set(ref _name, value); }
        public string IP { get; set; }
        public string Port { get; set; }
        public string QueryPort { get; set; }
        public string Defaultmap { get; set; }

        /// <summary>"2/40" while the server answers queries, otherwise only the limit from the config.</summary>
        public string Maxplayers { get => _maxplayers; set { if (Set(ref _maxplayers, value)) { Changed(nameof(PlayersText)); } } }
        public List<PlayerData> PlayerList { get; set; }
        public string Uptime { get => _uptime; set => Set(ref _uptime, value); }

        public string PlayersText
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Maxplayers)) { return string.Empty; }

                string[] parts = Maxplayers.Split('/');
                string limit = parts[parts.Length - 1].Trim();
                if (Status != "Started" && Status != "Not responding") { return $"0 / {limit}"; }

                // A running server that doesn't answer queries may have players
                return parts.Length == 2 && Status == "Started" ? $"{parts[0].Trim()} / {limit}" : $"– / {limit}";
            }
        }

        /// <summary>Errors in the console that came since the console of this server was last looked at.</summary>
        public int Errors
        {
            get => _errors;
            set
            {
                if (_errors == value) { return; }

                _errors = value;
                Changed(nameof(Errors));
                Changed(nameof(ErrorsText));
                Changed(nameof(ErrorsTip));
            }
        }

        /// <summary>The number next to the server name. Empty without errors.</summary>
        public string ErrorsText => ErrorCount(_errors);

        public string ErrorsTip => _errors <= 0 ? null
            : $"{ErrorCount(_errors)} new {(_errors == 1 ? "error" : "errors")} in the console of this server since you last looked at it. Select it and choose Errors above the console to read {(_errors == 1 ? "it" : "them")}.";

        public static string ErrorCount(int errors)
        {
            return errors <= 0 ? string.Empty : errors > 999 ? "999+" : errors.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Players online, null while the server gives no answer. Then nobody knows.</summary>
        public int? PlayersOnline
        {
            get
            {
                string[] parts = (Maxplayers ?? string.Empty).Split('/');
                return Status == "Started" && parts.Length == 2 && int.TryParse(parts[0], out int online) ? online : (int?)null;
            }
        }

        private bool Set(ref string field, string value, [CallerMemberName] string property = null)
        {
            if (field == value) { return false; }

            field = value;
            Changed(property);
            return true;
        }

        private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }
}
