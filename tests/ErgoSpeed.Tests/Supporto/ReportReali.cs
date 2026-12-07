using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.Tests.Supporto;

/// <summary>Report reali del sensore (ID 00 + 64 byte), catturati il 7/12/2026 con ProtocolProbe e USBPcap.</summary>
public static class ReportReali
{
    public static byte[] Dati1 => Esadecimale.Analizza(
        "00 24 45 01 2E B9 FF FF 07 24 44 01 A8 B9 FF FF 0F 24 43 01 66 B9 FF FF AE 24 42 01 F8 B8 FF FF " +
        "58 24 41 01 71 B9 FF FF 30 24 40 01 9D B9 FF FF 12 24 3F 01 92 B9 FF FF 88 24 3E 01 92 B9 FF FF 4F");

    public static byte[] Dati2 => Esadecimale.Analizza(
        "00 24 3D 01 38 B9 FF FF 07 24 3C 01 CC B8 FF FF 0F 24 3B 01 CC B8 FF FF AE 24 3A 01 A0 B8 FF FF " +
        "58 24 39 01 69 B8 FF FF 30 24 38 01 95 B8 FF FF 12 24 37 01 A0 B8 FF FF 88 24 36 01 CC B8 FF FF 4F");

    public static byte[] Riposo => Esadecimale.Analizza(
        "00 24 08 00 79 00 29 00 07 24 08 00 77 00 29 00 0F 24 08 00 77 00 29 00 AE 24 08 00 77 00 29 00 " +
        "58 24 08 00 77 00 29 00 30 24 08 00 77 00 29 00 12 24 08 00 77 00 29 00 88 24 08 00 77 00 29 00 4F");

    /// <summary>Filo che rientra sotto lo zero (catturato il 7/12/2026 alle 20:37): posizioni 2,1,1,0,-1,-1,-1,0.</summary>
    public static byte[] SottoZero => Esadecimale.Analizza(
        "00 24 02 00 21 A9 11 00 07 24 01 00 1F 70 EA FF 0F 24 01 00 89 FF D6 FF AA 24 00 00 8B FA EE FF " +
        "58 24 FF FF 67 F9 E1 FF 30 24 FF FF 7F FF D6 FF 12 24 FF FF 7F FF D6 FF 80 24 00 00 D5 7B 22 00 4F");

    /// <summary>
    /// Risposta a $D catturata il 7/12/2026 alle 20:31: solo i primi byte sono nuovi ("24 03"), il resto è il
    /// report di dati precedente rimasto nel buffer del sensore, con i marcatori 0x24 in tutti i record.
    /// </summary>
    public static byte[] RispostaIdentificazioneConResidui => Esadecimale.Analizza(
        "00 24 03 00 48 7A FC FF 07 24 29 00 D8 93 FC FF 0F 24 30 00 3B 33 FB FF AA 24 2F 00 B8 70 FB FF " +
        "58 24 2E 00 DD C3 FB FF 30 24 2D 00 4E FA FB FF 12 24 2C 00 48 7B FC FF 80 24 2B 00 42 7D FC FF 4F");

    /// <summary>Risposta al comando $D: "Scheda tipo 3". Non è un report di dati.</summary>
    public static byte[] RispostaIdentificazione => Esadecimale.Analizza(
        "00 24 03 5F 29 4E 02 49 07 08 09 0A 0B 0C 0D 0E 0F B0 51 B0 31 0C 08 11 AA 03 18 02 F1 08 01 11 " +
        "58 24 1A 24 DA 0C CA 05 30 AB 32 5A C5 21 CF 74 12 88 25 40 1C 48 37 40 80 5A 00 67 15 40 91 00 4F");
}
