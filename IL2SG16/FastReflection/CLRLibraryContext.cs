using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;

namespace IL2SG16.FastReflection
{
    internal sealed class CLRLibraryContext
    {
        private readonly List<CLRLibraryReader> m_paths;
        private static readonly CLRLibraryContext m_default = new();

        internal static CLRLibraryContext Default => m_default;

        private CLRLibraryContext() => m_paths = [];

        internal CLRLibraryReader Load(string path)
        {
            CLRLibraryReader? result = m_paths.Find(m => m.LoadedPath == Path.GetFullPath(path));
            if (result != null)
            {
                return result;
            }

            if (!File.Exists(path))
            {
                string? systemDir = RuntimeEnvironment.GetRuntimeDirectory();
                path = systemDir + path;
            }

            result = new(path);
            m_paths.Add(result);
            return result;
        }

        internal CLRLibraryReader Load(AssemblyRef reference)
        {
            return Load(reference.Name + ".dll");
        }

        internal void UnloadAll()
        {
            for (int i = 0; i < m_paths.Count; i++)
            {
                m_paths[i].Dispose();
            }

            m_paths.Clear();
        }
    }
}
