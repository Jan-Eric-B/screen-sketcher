using System.Runtime.InteropServices;

// Load native libraries only from the system folder (CA5392)
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
