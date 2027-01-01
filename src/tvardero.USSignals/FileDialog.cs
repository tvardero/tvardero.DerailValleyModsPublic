using System.Runtime.InteropServices;
using System.Text;

namespace tvardero.USSignals;

/// <summary>The open file dialog of nativefiledialog (https://github.com/mlabbe/nativefiledialog), from nfd.dll in the mod's folder.</summary>
internal static class FileDialog
{
    private const int ERROR = 0;
    private const int OKAY = 1;

    /// <returns>The file the player picked, or null if they cancelled.</returns>
    /// <exception cref="InvalidOperationException">The dialog could not be shown.</exception>
    public static string? Open(string modPath, string extension)
    {
        // The game does not look for DLLs in mod folders. Once loaded by its path, the imports below find it by name.
        var dll = Path.GetFullPath(Path.Combine(modPath, "nfd.dll"));
        if (LoadLibrary(dll) == IntPtr.Zero) throw new InvalidOperationException($"{dll} could not be loaded.");

        var result = NFD_OpenDialog(Utf8(extension), Utf8(""), out var path);
        if (result == ERROR) throw new InvalidOperationException(Text(NFD_GetError()));
        if (result != OKAY) return null;

        var picked = Text(path);
        NFD_Free(path);
        return picked;
    }

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text + '\0');

    private static string Text(IntPtr utf8)
    {
        var length = 0;
        while (Marshal.ReadByte(utf8, length) != 0) length++;
        var bytes = new byte[length];
        Marshal.Copy(utf8, bytes, 0, length);
        return Encoding.UTF8.GetString(bytes);
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibrary(string path);

    [DllImport("nfd", CallingConvention = CallingConvention.Cdecl)]
    private static extern int NFD_OpenDialog(byte[] filter, byte[] defaultPath, out IntPtr path);

    [DllImport("nfd", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr NFD_GetError();

    [DllImport("nfd", CallingConvention = CallingConvention.Cdecl)]
    private static extern void NFD_Free(IntPtr pointer);
}
