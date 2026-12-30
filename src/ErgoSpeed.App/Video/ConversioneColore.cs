namespace ErgoSpeed.App.Video;

/// <summary>Dai colori del video (NV12) a quelli dello schermo.</summary>
internal static unsafe class ConversioneColore
{
    private static readonly ParallelOptions Pochi = new() { MaxDegreeOfParallelism = 4 };

    public static void InBgra(byte* luce, byte* colore, FormatoImmagine f, byte[] bgra)
    {
        // coefficienti in 65536-esimi
        double scala = f.GammaPiena ? 1 : 255.0 / 219, tinta = f.GammaPiena ? 1 : 255.0 / 224;
        double kr = f.Bt709 ? 0.2126 : 0.299, kb = f.Bt709 ? 0.0722 : 0.114, kg = 1 - kr - kb;
        int zero = f.GammaPiena ? 0 : 16, cy = Fisso(scala), rv = Fisso(tinta * 2 * (1 - kr)), bu = Fisso(tinta * 2 * (1 - kb)),
            gu = Fisso(tinta * 2 * (1 - kb) * kb / kg), gv = Fisso(tinta * 2 * (1 - kr) * kr / kg);
        nint pLuce = (nint)luce, pColore = (nint)colore;
        Parallel.For(0, (f.Altezza + 15) / 16, Pochi, blocco =>
        {
            fixed (byte* uscita = bgra)
                for (int riga = blocco * 16; riga < Math.Min(f.Altezza, blocco * 16 + 16); riga++)
                {
                    byte* y = (byte*)pLuce + (long)(riga + f.Y) * f.Passo + f.X;
                    byte* uv = (byte*)pColore + (long)((riga + f.Y) / 2) * f.Passo + f.X;
                    uint* a = (uint*)uscita + (long)riga * f.Larghezza;
                    int r = 0, g = 0, b = 0;
                    for (int x = 0; x < f.Larghezza; x++)
                    {
                        if ((x & 1) == 0)
                        {
                            int u = uv[x] - 128, v = uv[x + 1] - 128;
                            (r, g, b) = (rv * v + 32768, -gu * u - gv * v + 32768, bu * u + 32768);
                        }
                        int l = cy * (y[x] - zero);
                        a[x] = 0xFF000000 | Byte((l + r) >> 16) << 16 | Byte((l + g) >> 16) << 8 | Byte((l + b) >> 16);
                    }
                }
        });
    }

    private static int Fisso(double x) => (int)Math.Round(x * 65536);
    private static uint Byte(int x) => (uint)x <= 255 ? (uint)x : x < 0 ? 0u : 255u;
}
