using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace VRC_OSC_Handy
{
    // Published builds keep only the app in the main folder and every library in lib\
    // (see MoveLibrariesToLibFolder in the .csproj). .NET only looks next to the exe
    // by itself, so this tells it to also look in lib\. In a normal build the
    // libraries are still next to the exe and these handlers are never asked.
    internal static class LibFolder
    {
        // Runs when this assembly loads, before App.Main touches any library type.
        [ModuleInitializer]
        internal static void Register()
        {
            string lib = Path.Combine(AppContext.BaseDirectory, "lib");
            if (!Directory.Exists(lib))
                return;

            AssemblyLoadContext.Default.Resolving += (context, name) =>
            {
                string path = Path.Combine(lib, name.Name + ".dll");
                return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
            };

            AssemblyLoadContext.Default.ResolvingUnmanagedDll += (assembly, name) =>
            {
                string path = Path.Combine(lib, name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? name : name + ".dll");
                return File.Exists(path) ? NativeLibrary.Load(path) : IntPtr.Zero;
            };
        }
    }
}
