using Codebase;
using Codebase.Configs;
using Newtonsoft.Json;
using System;
using System.IO;

namespace StatsTooltip.Configs {
    /// <summary>
    /// Class containing the configuration from stats/dalf_stats_clientconfig.json used for this mod.
    /// </summary>
    public class ClientConfig : IConfig {
        /// <summary>
        /// Bool, true if the info logs must be printed.
        /// </summary>
        public bool LogInfo { get; set; } = true;

        /// <summary>
        /// Bool, true if the stats must be logged in a text file.
        /// </summary>
        public bool LogClientSideStats { get; set; } = false;

        /// <summary>Allow a manual menu lookup on phlstats.com. No automatic lookups.</summary>
        public bool ShowQueueRecords { get; set; } = false;

        /// <summary>
        /// String, name of the mod.
        /// </summary>
        [JsonIgnore]
        public string ModName { get; } = Constants.MOD_NAME;

        /// <summary>
        /// String, full path for the config file (inside stats folder).
        /// </summary>
        [JsonIgnore]
        private readonly string _configPath = Path.Combine(Path.GetFullPath("."), "stats", "dalf_stats_clientconfig.json");

        /// <summary>
        /// Function that serialize the ClientConfig object.
        /// </summary>
        /// <returns>String, serialized ClientConfig.</returns>
        public override string ToString() {
            return JsonConvert.SerializeObject(this, Formatting.Indented);
        }

        /// <summary>
        /// Function that unserialize a ClientConfig.
        /// </summary>
        /// <param name="json">String, JSON that is the serialized ClientConfig.</param>
        /// <returns>ClientConfig, unserialized ClientConfig.</returns>
        internal static ClientConfig SetConfig(string json) {
            if (string.IsNullOrWhiteSpace(json))
                return new ClientConfig();
            ClientConfig parsed = JsonConvert.DeserializeObject<ClientConfig>(json);
            return parsed ?? new ClientConfig();
        }

        /// <summary>
        /// Function that reads the config file for the mod and create a ClientConfig object with it.
        /// Also creates the file with the default values, if it doesn't exists.
        /// </summary>
        /// <returns>ClientConfig, parsed config.</returns>
        internal static ClientConfig ReadConfig() {
            ClientConfig config = new ClientConfig();

            try {
                if (File.Exists(config._configPath)) {
                    string configFileContent = File.ReadAllText(config._configPath);
                    config = SetConfig(configFileContent);
                    Logging.Log($"Client config read.", config, true);
                }

                config.Save();
            }
            catch (Exception ex) {
                Logging.LogError($"Can't read/write the client config file/folder. (Permission error ?)\n{ex}", config ?? new ClientConfig());
                return config ?? new ClientConfig();
            }

            return config;
        }

        internal void Save() {
            if (string.IsNullOrEmpty(_configPath)) {
                Logging.LogError($"Can't write the client config file. ({nameof(_configPath)} null or empty)", this);
                return;
            }

            try {
                string dir = Path.GetDirectoryName(_configPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(_configPath, ToString());
            }
            catch (Exception ex) {
                Logging.LogError($"Can't write the client config file. (Permission error ?)\n{ex}", this);
            }

            Logging.Log($"Wrote client config : {ToString()}", this, true);
        }
    }
}
