using System.Collections.Concurrent;
using System.Runtime.Loader;

namespace Omniport
{
    /// <summary>
    /// Lets Entity Framework load a migrations assembly that was copied beside the application.
    /// A migrations project references its service, so the service can't reference it back. The
    /// assembly is then missing from the application's deps.json, and .NET doesn't look for it.
    /// </summary>
    public static class MigrationsAssemblies
    {
        private static readonly ConcurrentDictionary<string, bool> assemblyNames =
            new(StringComparer.OrdinalIgnoreCase);

        static MigrationsAssemblies() =>
            AssemblyLoadContext.Default.Resolving += (assemblyLoadContext, assemblyName) =>
            {
                string path = Path.Combine(AppContext.BaseDirectory, $"{assemblyName.Name}.dll");

                return assemblyName.Name is string name
                    && assemblyNames.ContainsKey(name)
                    && File.Exists(path)
                        ? assemblyLoadContext.LoadFromAssemblyPath(path)
                        : null;
            };

        public static void Register(string assemblyName) =>
            assemblyNames.TryAdd(assemblyName, true);
    }
}
