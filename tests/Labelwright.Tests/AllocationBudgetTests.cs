using System;
using Xunit;

namespace Labelwright.Tests;

public class AllocationBudgetTests
{
    private const string RepresentativeLabel =
        "^XA^PW799^LL799^CI28" +
        "^FT406,762^BY3,3,202^BCB,,Y,N^FD>;100200300400^FS" +
        "^FO489,89^GB105,691,4^FS" +
        "^FT515,748^A0B,19,28^FH\\^FDİBRAHİM ŞÜKRÜ AĞAOĞLU ÖZTÜRK^FS" +
        "^FT538,748^A0B,19,28^FH\\^FDGÜMÜŞSUYU MAH. IHLAMUR YILDIZ CAD.^FS" +
        "^FT561,748^A0B,19,28^FH\\^FDÇAĞLAYAN SOK. DAIRE 2, 02002,^FS" +
        "^FO18,225^GB77,551,4^FS" +
        "^FT42,747^A0B,17,24^FH\\^FDŞİMŞEK ĞÜNEŞ İNŞAAT ÖZEL TİCARET^FS" +
        "^FT63,747^A0B,17,24^FH\\^FDATATÜRK CAD. ÇİÇEK SOK. ÖĞRETMEN^FS" +
        "^FT175,777^A0B,37,40^FH\\^FDR12^FS" +
        "^FT484,779^A0B,46,58^FH\\^FD1234567890^FS" +
        "^FT676,786^A0B,23,36^FH\\^FDİSTANBUL ŞİŞLİ AKTARMA^FS" +
        "^FT786,290^A0B,99,153^FH\\^FDİST^FS" +
        "^BY2,3,60^FT683,300^BCB,,Y,N^FD>;123456789012^FS" +
        "^FT194,38^A0N,21,16^FH\\^FDTakip No:123456789 MSI:MSI-77 ÇANAKKALE ŞUBE 0015 03.12.2026^FS" +
        "^FO600,500^BQN,2,4^FDQA,https://example.com/x?id=42^FS" +
        "^XZ";

    private const long BudgetBytes = 400 * 1024;

    [Fact]
    public void RepresentativeLabelStaysWithinTheAllocationBudget()
    {
        for (int i = 0; i < 20; i++)
        {
            ZplRenderer.RenderPng(RepresentativeLabel);
        }

        const int runs = 30;
        long before = GC.GetAllocatedBytesForCurrentThread();
        int pngBytes = 0;
        for (int i = 0; i < runs; i++)
        {
            pngBytes += ZplRenderer.RenderPng(RepresentativeLabel)[0].Length;
        }

        long perRender = (GC.GetAllocatedBytesForCurrentThread() - before) / runs;
        long excludingPng = perRender - (pngBytes / runs);
        Assert.True(excludingPng < BudgetBytes, $"allocated {excludingPng} bytes per render excluding the PNG");
    }
}
