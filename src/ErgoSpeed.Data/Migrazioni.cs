using ErgoSpeed.Analysis.Ripetizioni;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

/// <summary>Schema del database, un passo per versione (PRAGMA user_version). I passi già applicati non cambiano mai.</summary>
internal static class Migrazioni
{
    private static readonly string[] Passi =
    [
        """
        CREATE TABLE Atleta (
            Id INTEGER PRIMARY KEY, Nome TEXT NOT NULL, Cognome TEXT NOT NULL DEFAULT '',
            Squadra TEXT, DataNascita TEXT, Note TEXT);
        CREATE TABLE MassaCorporea (
            Id INTEGER PRIMARY KEY, AtletaId INTEGER NOT NULL REFERENCES Atleta(Id) ON DELETE CASCADE,
            Data TEXT NOT NULL, Kg REAL NOT NULL);
        CREATE TABLE Esercizio (
            Id INTEGER PRIMARY KEY, Nome TEXT NOT NULL UNIQUE, ConcentricaVersoAlto INTEGER NOT NULL,
            IniziaConEccentrica INTEGER NOT NULL, QuotaMassaCorporea REAL NOT NULL, MvtMs REAL NOT NULL,
            AmpiezzaMinimaMm REAL NOT NULL, SogliaPerdita REAL);
        CREATE TABLE SogliaAtletaEsercizio (
            AtletaId INTEGER NOT NULL REFERENCES Atleta(Id) ON DELETE CASCADE,
            EsercizioId INTEGER NOT NULL REFERENCES Esercizio(Id) ON DELETE CASCADE,
            Soglia REAL NOT NULL, PRIMARY KEY (AtletaId, EsercizioId));
        CREATE TABLE Sessione (
            Id INTEGER PRIMARY KEY, AtletaId INTEGER NOT NULL REFERENCES Atleta(Id) ON DELETE CASCADE,
            DataOra TEXT NOT NULL, MassaCorporeaKg REAL NOT NULL, Tipo INTEGER NOT NULL,
            ZonaMinPercento REAL, ZonaMaxPercento REAL, Note TEXT);
        CREATE TABLE Serie (
            Id INTEGER PRIMARY KEY, SessioneId INTEGER NOT NULL REFERENCES Sessione(Id) ON DELETE CASCADE,
            EsercizioId INTEGER NOT NULL REFERENCES Esercizio(Id), CaricoKg REAL NOT NULL, Ordine INTEGER NOT NULL,
            Stato INTEGER NOT NULL, Riferimento TEXT NOT NULL, SogliaUsata REAL NOT NULL, Metrica INTEGER NOT NULL,
            UNIQUE (SessioneId, Ordine));
        CREATE TABLE CampioniSerie (
            SerieId INTEGER PRIMARY KEY REFERENCES Serie(Id) ON DELETE CASCADE,
            Dati BLOB NOT NULL, VersioneFormato INTEGER NOT NULL);
        CREATE TABLE Ripetizione (
            Id INTEGER PRIMARY KEY, SerieId INTEGER NOT NULL REFERENCES Serie(Id) ON DELETE CASCADE,
            Numero INTEGER NOT NULL, Esclusa INTEGER NOT NULL, Perdita REAL,
            ConInizioS REAL, ConAmpiezzaMm REAL, ConDurataS REAL, ConVelocitaMediaMs REAL, ConVelocitaPiccoMs REAL,
            ConTempoAlPiccoS REAL, ConPosizionePiccoMm REAL,
            EccInizioS REAL, EccAmpiezzaMm REAL, EccDurataS REAL, EccVelocitaMediaMs REAL, EccVelocitaPiccoMs REAL,
            EccTempoAlPiccoS REAL, EccPosizionePiccoMm REAL,
            PropDurataS REAL, PropPercentuale REAL, MpvMs REAL, ForzaMediaN REAL, PotenzaMediaW REAL, PotenzaPiccoW REAL,
            UNIQUE (SerieId, Numero));
        CREATE TABLE Impostazioni (Chiave TEXT PRIMARY KEY, Valore TEXT NOT NULL);
        INSERT INTO Esercizio (Nome, ConcentricaVersoAlto, IniziaConEccentrica, QuotaMassaCorporea, MvtMs, AmpiezzaMinimaMm)
        VALUES ('Squat', 1, 1, 1.0, 0.30, 100),
               ('Panca piana', 1, 1, 0.0, 0.17, 100),
               ('Stacco da terra', 1, 0, 1.0, 0.15, 100),
               ('Salto (CMJ)', 1, 1, 1.0, 0.30, 100),
               ('Trazioni alla sbarra', 1, 0, 1.0, 0.20, 100);
        """,
        """
        ALTER TABLE Serie ADD COLUMN Origine INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Serie ADD COLUMN FileOrigine TEXT;
        CREATE INDEX IX_Sessione_Atleta ON Sessione (AtletaId, DataOra);
        CREATE INDEX IX_Serie_Sessione ON Serie (SessioneId);
        CREATE INDEX IX_Serie_FileOrigine ON Serie (FileOrigine COLLATE NOCASE);
        """,
        """
        ALTER TABLE Serie ADD COLUMN ImprontaOrigine TEXT;
        CREATE INDEX IX_Serie_ImprontaOrigine ON Serie (ImprontaOrigine);
        """,
        """
        CREATE TABLE ProfiloCaricoVelocita (
            Id INTEGER PRIMARY KEY,
            AtletaId INTEGER NOT NULL REFERENCES Atleta(Id) ON DELETE CASCADE,
            EsercizioId INTEGER NOT NULL REFERENCES Esercizio(Id) ON DELETE CASCADE,
            Data TEXT NOT NULL,
            SessioneId INTEGER REFERENCES Sessione(Id) ON DELETE SET NULL,
            Metrica INTEGER NOT NULL, A REAL NOT NULL, B REAL NOT NULL, R2 REAL NOT NULL, MvtMs REAL NOT NULL,
            UnoRmKg REAL NOT NULL, CaricoMinKg REAL NOT NULL, CaricoMaxKg REAL NOT NULL, Punti TEXT NOT NULL);
        CREATE INDEX IX_ProfiloCaricoVelocita_Atleta ON ProfiloCaricoVelocita (AtletaId, EsercizioId, Data);
        CREATE TABLE ProfiloForzaVelocita (
            Id INTEGER PRIMARY KEY,
            ProfiloCaricoVelocitaId INTEGER NOT NULL UNIQUE REFERENCES ProfiloCaricoVelocita(Id) ON DELETE CASCADE,
            F0N REAL NOT NULL, V0Ms REAL NOT NULL, PmaxW REAL NOT NULL, Sfv REAL NOT NULL, R2 REAL NOT NULL,
            MassaCorporeaKg REAL NOT NULL, CaricoOttimaleKg REAL, Punti TEXT NOT NULL);
        ALTER TABLE Serie ADD COLUMN ProfiloId INTEGER REFERENCES ProfiloCaricoVelocita(Id) ON DELETE SET NULL;
        """,
        string.Concat(new[] { "Con", "Ecc" }.SelectMany(fase => MisureDinamiche.Nomi.Select(n =>
            $"ALTER TABLE Ripetizione ADD COLUMN {fase}{n} REAL;\n"))) +
        "ALTER TABLE Ripetizione ADD COLUMN DinamicaCalcolata INTEGER NOT NULL DEFAULT 0;\n",
        // 1.0.5: RFD di frenata e RFD vuota sotto 0,1 s; all'avvio RicalcolaMetricheEstese rifà le serie con campioni
        "UPDATE Ripetizione SET DinamicaCalcolata = 0 WHERE SerieId IN (SELECT SerieId FROM CampioniSerie);\n",
        // 1.0.7: obiettivo di profondità (facoltativo) per atleta ed esercizio
        """
        CREATE TABLE ObiettivoProfondita (
            AtletaId INTEGER NOT NULL REFERENCES Atleta(Id) ON DELETE CASCADE,
            EsercizioId INTEGER NOT NULL REFERENCES Esercizio(Id) ON DELETE CASCADE,
            Mm REAL NOT NULL, PRIMARY KEY (AtletaId, EsercizioId));
        """,
        // 1.0.12: spostamenti dalla posizione iniziale; come nella 1.0.5 le serie con campioni si ricalcolano all'avvio
        """
        ALTER TABLE Ripetizione ADD COLUMN EccDaInizialeMm REAL;
        ALTER TABLE Ripetizione ADD COLUMN ConOltreInizialeMm REAL;
        UPDATE Ripetizione SET DinamicaCalcolata = 0 WHERE SerieId IN (SELECT SerieId FROM CampioniSerie);
        """,
        // 1.0.13: discesa misurata fino al punto più basso, non fino a quando rallenta sotto la soglia
        "UPDATE Ripetizione SET DinamicaCalcolata = 0 WHERE SerieId IN (SELECT SerieId FROM CampioniSerie);\n",
        // 1.0.14: nei salti la salita finisce allo stacco; RFD di frenata vuota nelle discese lente, dove la forza supera di
        // poco il peso
        "UPDATE Ripetizione SET DinamicaCalcolata = 0 WHERE SerieId IN (SELECT SerieId FROM CampioniSerie);\n",
        // 1.0.21: correzioni dopo il salvataggio (una riga di testo per correzione) e divisione delle serie miste
        """
        ALTER TABLE Serie ADD COLUMN Correzioni TEXT;
        ALTER TABLE Serie ADD COLUMN DivisaDa INTEGER;
        """,
        // 1.0.22: profilo creato solo con le ripetizioni entro un intervallo di profondità (facoltativo)
        """
        ALTER TABLE ProfiloCaricoVelocita ADD COLUMN ProfonditaMinMm REAL;
        ALTER TABLE ProfiloCaricoVelocita ADD COLUMN ProfonditaMaxMm REAL;
        """,
        // 1.0.28: tempo al picco di V dall'inversione (le altre misure restano dalla soglia) e V media = spostamento ÷ durata
        """
        ALTER TABLE Ripetizione ADD COLUMN ConAnticipoInversioneS REAL;
        UPDATE Ripetizione SET DinamicaCalcolata = 0 WHERE SerieId IN (SELECT SerieId FROM CampioniSerie);
        """,
        // 1.0.28: video collegati alle serie; i file stanno nella cartella dei video, qui solo il percorso
        """
        CREATE TABLE VideoSerie (
            Id INTEGER PRIMARY KEY,
            SerieId INTEGER NOT NULL REFERENCES Serie(Id) ON DELETE CASCADE,
            Percorso TEXT NOT NULL COLLATE NOCASE,
            Aggiunto TEXT NOT NULL,
            UNIQUE (SerieId, Percorso)
        );
        """,
        // 1.0.36: ora di fine della serie, per capire dove finisce una seduta; vuota nelle serie di prima
        "ALTER TABLE Serie ADD COLUMN RegistrataIl TEXT;\n",
        // 1.0.38: sincronizzazione del video con la serie (uno o due istanti in comune) e rotazione dell'immagine in gradi
        """
        ALTER TABLE VideoSerie ADD COLUMN Video1S REAL;
        ALTER TABLE VideoSerie ADD COLUMN Serie1S REAL;
        ALTER TABLE VideoSerie ADD COLUMN Video2S REAL;
        ALTER TABLE VideoSerie ADD COLUMN Serie2S REAL;
        ALTER TABLE VideoSerie ADD COLUMN Rotazione INTEGER NOT NULL DEFAULT 0;
        """,
    ];

    public static int VersioneCorrente => Passi.Length;

    /// <summary>Applica i passi mancanti; finoA (solo per i test) si ferma a quella versione.</summary>
    public static void Applica(SqliteConnection connessione, int? finoA = null)
    {
        int ultima = Math.Min(finoA ?? Passi.Length, Passi.Length);
        for (long v = Versione(connessione); v < ultima; v++)
        {
            using var transazione = connessione.BeginTransaction();
            using var comando = connessione.CreateCommand();
            comando.Transaction = transazione;
            comando.CommandText = Passi[v] + $"\nPRAGMA user_version = {v + 1};";
            comando.ExecuteNonQuery();
            transazione.Commit();
        }
    }

    public static long Versione(SqliteConnection connessione)
    {
        using var comando = connessione.CreateCommand();
        comando.CommandText = "PRAGMA user_version";
        return (long)comando.ExecuteScalar()!;
    }
}
