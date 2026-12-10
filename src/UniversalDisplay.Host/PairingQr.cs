using Net.Codecrete.QrCodeGenerator;

namespace UniversalDisplay.Host;

public static class PairingQr
{
    public static byte[] Encode(string invitation) => QrCode.EncodeText(invitation, QrCode.Ecc.Medium).ToPngBitmap(5, 4);
}
