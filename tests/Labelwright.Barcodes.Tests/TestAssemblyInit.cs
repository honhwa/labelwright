using System.Runtime.CompilerServices;
using System.Text;

namespace Labelwright.Barcodes.Tests;

internal static class TestAssemblyInit
{
    [ModuleInitializer]
    internal static void RegisterCodePages()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }
}
