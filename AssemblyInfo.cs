using System.Reflection;

[assembly: AssemblyTitle("Tigrulya2000")]
[assembly: AssemblyProduct("Tigrulya2000")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion(Tigrulya2000.ClientVersion.File)]
[assembly: AssemblyInformationalVersion(Tigrulya2000.ClientVersion.Display)]

namespace Tigrulya2000
{
    internal static class ClientVersion
    {
        private const string Base = "1.0.0";
        private const string Build = "30";

        public const string File = Base + "." + Build;
        public const string Display = Base + "-dev." + Build;
    }
}
