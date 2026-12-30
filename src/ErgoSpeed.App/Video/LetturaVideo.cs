using System.Runtime.InteropServices;

namespace ErgoSpeed.App.Video;

/// <summary>Come sono disposti i pixel di un fotogramma decodificato (NV12: luminosità, poi colore a metà risoluzione).</summary>
internal readonly record struct FormatoImmagine(int Larghezza, int Altezza, int Passo, int AltezzaMemoria, int X, int Y, bool Bt709, bool GammaPiena,
    double RapportoPixel);

/// <summary>
/// Legge i fotogrammi di un video uno dopo l'altro con i decodificatori di Windows (Media Foundation), ognuno con il suo istante vero.
/// Va usata da un solo thread.
/// </summary>
internal sealed unsafe class LetturaVideo : IDisposable
{
    private const uint PrimoVideo = 0xFFFFFFFC, Tutti = 0xFFFFFFFE, Origine = 0xFFFFFFFF;
    private const int FineDelVideo = 0x2, FormatoCambiato = 0x20, ErroreLettura = 0x1;

    private static readonly Guid TipoPrincipale = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    private static readonly Guid Sottotipo = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    private static readonly Guid Video = new("73646976-0000-0010-8000-00aa00389b71");
    private static readonly Guid Nv12 = new("3231564e-0000-0010-8000-00aa00389b71");
    private static readonly Guid Dimensioni = new("1652c33d-d6b2-4012-b834-72030849a37d");
    private static readonly Guid PassoRiga = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    private static readonly Guid AreaVisibile = new("d7388766-18fe-48c6-a177-ee894867c8c4");
    private static readonly Guid FormaPixel = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
    private static readonly Guid MatriceColore = new("3e23d450-2c75-4d25-a00e-b91670d12327");
    private static readonly Guid GammaNominale = new("c21b8ee5-b956-4071-8daf-325edf5cab11");
    private static readonly Guid ElaborazioneAvanzata = new("0f81da2c-b537-4672-a8b2-a681b17307a3");
    private static readonly Guid GestoreScheda = new("ec822da2-e1e9-4b29-a0d8-563c719f5269");
    private static readonly Guid AccessoDaPiuThread = new("9b7e4e00-342c-4106-a19f-4f2704f689f0");
    private static readonly Guid Durata = new("6c990d33-bb8e-477a-8598-0d5d96fcd88a");

    private nint _lettore, _campione, _scheda, _gestore;

    public double DurataS { get; }
    public FormatoImmagine Formato { get; private set; }

    /// <summary>Istante del fotogramma letto per ultimo.</summary>
    public double TempoS { get; private set; } = double.NaN;

    /// <param name="conScheda">Decodifica con la scheda grafica, se c'è: molto meno lavoro per il processore.</param>
    /// <exception cref="COMException">Windows non sa leggere il file.</exception>
    public LetturaVideo(string percorso, bool conScheda)
    {
        Controlla(MFStartup(0x20070, 1));
        nint attributi = 0, tipo = 0;
        try
        {
            Controlla(MFCreateAttributes(out attributi, 2));
            ImpostaIntero(attributi, ElaborazioneAvanzata, 1); // converte in NV12 anche i video a 10 bit
            if (conScheda && CollegaScheda())
            {
                var chiave = GestoreScheda;
                Controlla(((delegate* unmanaged<nint, Guid*, nint, int>)Metodo(attributi, 27))(attributi, &chiave, _gestore));
            }
            Controlla(MFCreateSourceReaderFromURL(percorso, attributi, out _lettore));
            Controlla(((delegate* unmanaged<nint, uint, int, int>)Metodo(_lettore, 4))(_lettore, Tutti, 0));
            Controlla(((delegate* unmanaged<nint, uint, int, int>)Metodo(_lettore, 4))(_lettore, PrimoVideo, 1));
            Controlla(MFCreateMediaType(out tipo));
            ImpostaGuid(tipo, TipoPrincipale, Video);
            ImpostaGuid(tipo, Sottotipo, Nv12);
            Controlla(((delegate* unmanaged<nint, uint, uint*, nint, int>)Metodo(_lettore, 7))(_lettore, PrimoVideo, null, tipo));
            LeggiFormato();
            Variante v = default;
            var durata = Durata;
            Controlla(((delegate* unmanaged<nint, uint, Guid*, Variante*, int>)Metodo(_lettore, 12))(_lettore, Origine, &durata, &v));
            DurataS = v.Valore / 1e7;
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            Rilascia(ref tipo);
            Rilascia(ref attributi);
        }
    }

    private bool CollegaScheda()
    {
        const uint video = 0x800, bgra = 0x20;
        if (D3D11CreateDevice(0, 1, 0, video | bgra, 0, 0, 7, out _scheda, 0, 0) < 0) return false;
        // la usano insieme il nostro thread e quelli di Windows
        var chiave = AccessoDaPiuThread;
        Controlla(Marshal.QueryInterface(_scheda, in chiave, out nint accesso));
        ((delegate* unmanaged<nint, int, int>)Metodo(accesso, 5))(accesso, 1);
        Rilascia(ref accesso);
        Controlla(MFCreateDXGIDeviceManager(out uint numero, out _gestore));
        Controlla(((delegate* unmanaged<nint, nint, uint, int>)Metodo(_gestore, 7))(_gestore, _scheda, numero));
        return true;
    }

    /// <summary>Il prossimo fotogramma letto è quello chiave che precede l'istante, o uno poco prima.</summary>
    public void VaiPrimaDi(double tempoS)
    {
        Rilascia(ref _campione);
        Variante v = new() { Tipo = 20, Valore = (long)(Math.Max(0, tempoS) * 1e7) };
        Guid formato = default;
        Controlla(((delegate* unmanaged<nint, Guid*, Variante*, int>)Metodo(_lettore, 8))(_lettore, &formato, &v));
    }

    /// <summary>Decodifica il fotogramma successivo; false alla fine del video.</summary>
    public bool Avanti()
    {
        Rilascia(ref _campione);
        while (true)
        {
            uint stato = 0;
            long tempo = 0;
            nint campione = 0;
            Controlla(((delegate* unmanaged<nint, uint, uint, uint*, uint*, long*, nint*, int>)Metodo(_lettore, 9))(
                _lettore, PrimoVideo, 0, null, &stato, &tempo, &campione));
            _campione = campione;
            if ((stato & ErroreLettura) != 0) throw new COMException("Lettura del video interrotta.");
            if ((stato & FormatoCambiato) != 0) LeggiFormato();
            if (campione != 0)
            {
                TempoS = tempo / 1e7;
                return true;
            }
            if ((stato & FineDelVideo) != 0) return false;
        }
    }

    /// <summary>Copia il fotogramma letto per ultimo in BGRA.</summary>
    public void Copia(byte[] bgra)
    {
        nint memoria = 0;
        Controlla(((delegate* unmanaged<nint, nint*, int>)Metodo(_campione, 41))(_campione, &memoria));
        try
        {
            byte* dati;
            uint lunghezza;
            Controlla(((delegate* unmanaged<nint, byte**, uint*, uint*, int>)Metodo(memoria, 3))(memoria, &dati, null, &lunghezza));
            try
            {
                var f = Formato;
                // la memoria può avere righe in più in fondo, che il formato non dice
                int altezza = Math.Max(f.AltezzaMemoria, (int)(lunghezza / 3 * 2 / f.Passo));
                if ((long)f.Passo * altezza * 3 / 2 > lunghezza) throw new COMException("Fotogramma incompleto.");
                ConversioneColore.InBgra(dati, dati + (long)f.Passo * altezza, f, bgra);
            }
            finally
            {
                ((delegate* unmanaged<nint, int>)Metodo(memoria, 4))(memoria);
            }
        }
        finally
        {
            Rilascia(ref memoria);
        }
    }

    public void Dispose()
    {
        Rilascia(ref _campione);
        Rilascia(ref _lettore);
        Rilascia(ref _gestore);
        Rilascia(ref _scheda);
        MFShutdown();
    }

    private void LeggiFormato()
    {
        nint tipo = 0;
        Controlla(((delegate* unmanaged<nint, uint, nint*, int>)Metodo(_lettore, 6))(_lettore, PrimoVideo, &tipo));
        try
        {
            var chiave = Dimensioni;
            ulong misura = 0;
            Controlla(((delegate* unmanaged<nint, Guid*, ulong*, int>)Metodo(tipo, 8))(tipo, &chiave, &misura));
            int larghezza = (int)(misura >> 32), altezza = (int)(misura & 0xFFFFFFFF);
            int passo = Intero(tipo, PassoRiga) is { } p and > 0 ? p : larghezza;
            var (x, y, l, a) = (0, 0, larghezza, altezza);
            // il decodificatore arrotonda le righe (1088 invece di 1080): qui c'è la parte da mostrare
            chiave = AreaVisibile;
            Area area = default;
            if (((delegate* unmanaged<nint, Guid*, Area*, uint, uint*, int>)Metodo(tipo, 15))(tipo, &chiave, &area, (uint)sizeof(Area), null) >= 0
                && area is { Larghezza: > 0, Altezza: > 0 } && area.X + area.Larghezza <= larghezza && area.Y + area.Altezza <= altezza)
                (x, y, l, a) = (area.X & ~1, area.Y & ~1, area.Larghezza, area.Altezza);
            chiave = FormaPixel;
            ulong forma = 0;
            double rapporto = ((delegate* unmanaged<nint, Guid*, ulong*, int>)Metodo(tipo, 8))(tipo, &chiave, &forma) >= 0
                              && forma >> 32 != 0 && (uint)forma != 0 ? (double)(forma >> 32) / (uint)forma : 1;
            int matrice = Intero(tipo, MatriceColore) ?? 0;
            Formato = new FormatoImmagine(l, a, passo, altezza, x, y, matrice == 0 ? altezza >= 720 : matrice != 2, Intero(tipo, GammaNominale) == 1, rapporto);
        }
        finally
        {
            Rilascia(ref tipo);
        }
    }

    private static int? Intero(nint attributi, Guid chiave)
    {
        uint valore = 0;
        return ((delegate* unmanaged<nint, Guid*, uint*, int>)Metodo(attributi, 7))(attributi, &chiave, &valore) >= 0 ? (int)valore : null;
    }

    private static void ImpostaIntero(nint attributi, Guid chiave, uint valore) =>
        Controlla(((delegate* unmanaged<nint, Guid*, uint, int>)Metodo(attributi, 21))(attributi, &chiave, valore));

    private static void ImpostaGuid(nint attributi, Guid chiave, Guid valore) =>
        Controlla(((delegate* unmanaged<nint, Guid*, Guid*, int>)Metodo(attributi, 24))(attributi, &chiave, &valore));

    /// <summary>Le interfacce si chiamano per posizione nella tabella dei metodi (mfobjects.h, mfreadwrite.h).</summary>
    private static nint Metodo(nint oggetto, int indice) => (*(nint**)oggetto)[indice];

    private static void Controlla(int esito) => Marshal.ThrowExceptionForHR(esito, -1);

    private static void Rilascia(ref nint oggetto)
    {
        if (oggetto != 0) Marshal.Release(oggetto);
        oggetto = 0;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct Variante
    {
        [FieldOffset(0)] public ushort Tipo;
        [FieldOffset(8)] public long Valore;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Area
    {
        public ushort XFrazione;
        public short X;
        public ushort YFrazione;
        public short Y;
        public int Larghezza, Altezza;
    }

    [DllImport("mfplat.dll")] private static extern int MFStartup(uint versione, uint opzioni);
    [DllImport("mfplat.dll")] private static extern int MFShutdown();
    [DllImport("mfplat.dll")] private static extern int MFCreateAttributes(out nint attributi, uint quanti);
    [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out nint tipo);
    [DllImport("mfplat.dll")] private static extern int MFCreateDXGIDeviceManager(out uint numero, out nint gestore);
    [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(nint adattatore, int tipo, nint programma, uint opzioni, nint livelli, uint quanti, uint sdk,
        out nint scheda, nint livello, nint contesto);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] private static extern int MFCreateSourceReaderFromURL(string percorso, nint attributi, out nint lettore);
}
