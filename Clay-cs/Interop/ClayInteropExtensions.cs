using System.Runtime.InteropServices;

namespace Clay_cs;

internal static unsafe partial class ClayInterop
{
    [DllImport("Clay", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern byte Clay_HasActiveTransitions();

    [DllImport("Clay", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern void Clay_ClearScrollContainers();
}
