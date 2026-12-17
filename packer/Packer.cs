using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Newtonsoft.Json;

namespace ProjectOrbitalRing
{
    internal static class Packer
    {
        private const string SolutionPath = @"..\..\..";

        internal static void Main()
        {
            string releasePath = Path.Combine(SolutionPath, "release");
            string pluginsPath = Path.Combine(releasePath, "plugins");
            string bundledNewtonsoft = Path.Combine(pluginsPath, "Newtonsoft.Json.dll");
            if (File.Exists(bundledNewtonsoft)) File.Delete(bundledNewtonsoft);

            string resourceDll = Path.Combine(pluginsPath, "ProjectOrbitalRing.Resource.dll");
            if (!File.Exists(resourceDll))
                throw new FileNotFoundException("Missing companion resource assembly in release/plugins.", resourceDll);

            foreach (string path in Directory.GetFiles(releasePath, "*.zip").Where(File.Exists)) File.Delete(path);

            File.WriteAllText(Path.Combine(releasePath, "manifest.json"),
                JsonConvert.SerializeObject(new ManifestObject(), Formatting.Indented));

            var zipName = $"OrbitalRing-v{ProjectOrbitalRing.VERSION}{ProjectOrbitalRing.DEBUGVERSION}.zip";

            string archive = Path.Combine(SolutionPath, zipName);

            if (File.Exists(archive)) File.Delete(archive);

            ZipFile.CreateFromDirectory(releasePath, archive);

            File.Move(archive, Path.Combine(releasePath, zipName));

            Process.Start("explorer", releasePath);
        }
    }

    public class ManifestObject
    {
        [JsonProperty("name")] public string Name { get; set; } = "OrbitalRing";

        [JsonProperty("author")] public string Author { get; set; } = "ProfessorCat305";

        [JsonProperty("version_number")] public string VersionNumber { get; set; } = ProjectOrbitalRing.VERSION;

        [JsonProperty("website_url")] public string WebsiteURL { get; set; } = "https://github.com/ProfessorCat305/Cosmogenesis-MOD";

        [JsonProperty("description")]
        public string Description { get; set; } = "构建星环，探索宇宙。Constructing the Orbital Ring, Exploring the Universe.";

        [JsonProperty("dependencies")]
        public string[] Dependencies { get; set; } = { "DSPModding-DSPCore-0.2.0" };
    }
}
