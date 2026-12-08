using System.Text;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class FormatoRiepilogoTest : IDisposable
{
    private readonly string _cartella = Directory.CreateTempSubdirectory("ergospeed-riepilogo-").FullName;

    public void Dispose() => Directory.Delete(_cartella, recursive: true);

    private string File1252(string nome, string testo)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string percorso = Path.Combine(_cartella, nome);
        File.WriteAllText(percorso, testo, Encoding.GetEncoding(1252));
        return percorso;
    }

    [Fact]
    public void LeggeIlRiepilogoDelVecchioProgramma()
    {
        var riepilogo = FormatoRiepilogo.LeggiFile(Percorsi.Dati("riepilogo_2024-11-02.csv"));

        Assert.Equal(new DateTime(2024, 11, 2, 13, 14, 33), riepilogo.DataOra);
        Assert.Equal(5, riepilogo.Righe.Count);
        var prima = riepilogo.Righe[0];
        Assert.Equal(("matteo", "squat", 10.0, 1), (prima.Nome, prima.Esercizio, prima.CaricoKg, prima.Misure.Numero));
        var con = prima.Misure.Concentrica;
        Assert.Equal((0.0, 0.51, 654.0, 1.273, 2.564, 0.29, 372.0),
            (con.InizioS, con.DurataS, con.AmpiezzaMm, con.VelocitaMediaMs, con.VelocitaPiccoMs, con.TempoAlPiccoS, con.PosizionePiccoMm));
        var ecc = prima.Misure.Eccentrica!;
        Assert.Equal((1.02, 665.0, 0.655, 1.541), (ecc.DurataS, ecc.AmpiezzaMm, ecc.VelocitaMediaMs, ecc.VelocitaPiccoMs));
        Assert.True(double.IsNaN(prima.Misure.Propulsiva.MpvMs));
        Assert.Equal(new[] { 654.0, 681, 681, 714, 679 }, riepilogo.Righe.Select(r => r.Misure.Concentrica.AmpiezzaMm));
    }

    [Fact]
    public void Riconosci_GrezzoRiepilogoEAltro()
    {
        Assert.Equal(TipoFileVecchio.Grezzo, FormatoRiepilogo.Riconosci(Percorsi.Dati("registrazione_2024-11-02.csv")));
        Assert.Equal(TipoFileVecchio.Riepilogo, FormatoRiepilogo.Riconosci(Percorsi.Dati("riepilogo_2024-11-02.csv")));
        Assert.Equal(TipoFileVecchio.Sconosciuto, FormatoRiepilogo.Riconosci(File1252("lista.csv", "Nome;Cognome\nAnna;Bianchi\n")));
        Assert.Equal(TipoFileVecchio.Sconosciuto, FormatoRiepilogo.Riconosci(File1252("vuoto.csv", "")));
    }

    [Fact]
    public void RigheRovinateScartate_AccentiInWindows1252()
    {
        var percorso = File1252("riepilogo.csv",
            "05 12 2024;09:00:00;\n" +
            "Nome;Esercizio;Carico;N°Rip;Tempo;Durata;Spost;Vmedia;Vmax;TdiVmax;SdiVmax;Durata;Spost;Vmedia;Vmax;TdiVmax;SdiVmax;NOTA;\n" +
            "Niccolò;panca;40.0; 1 ;0.00;0.80;400.00;500.00;900.00;0.30;200.00;1.00;-410.00;-400.00;-700.00;0.40;210.00;ok;\n" +
            "Niccolò;panca;40.0; x ;0.00;0.80;400.00\n" +
            "Niccolò;panca;40.0; 2 ;2.00;0.");

        var riepilogo = FormatoRiepilogo.LeggiFile(percorso);

        var riga = Assert.Single(riepilogo.Righe);
        Assert.Equal(("Niccolò", "ok", 0.5), (riga.Nome, riga.Nota, riga.Misure.Concentrica.VelocitaMediaMs));
    }

    [Fact]
    public void NessunaRipetizioneOIntestazioneSbagliata_ErroreChiaro()
    {
        var soloIntestazione = File1252("vuoto.csv", "05 12 2024;09:00:00;\nNome;Esercizio;Carico;N°Rip;\n");
        var altro = File1252("altro.csv", "Ergo01;\nTempo;Posizione\n");

        Assert.Contains("nessuna ripetizione", Assert.Throws<FormatException>(() => FormatoRiepilogo.LeggiFile(soloIntestazione)).Message);
        Assert.Contains("non è un riepilogo", Assert.Throws<FormatException>(() => FormatoRiepilogo.LeggiFile(altro)).Message);
    }
}
