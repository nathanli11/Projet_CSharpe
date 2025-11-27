using YahooFinanceApi;
using System.Globalization;
using System.IO;

namespace Best_Worst_Of_Options
{
    public class Data
    // Classe data qui gere l importation, le nettoyage et la conversion des donnes
    {
        public List<string> Tickers { get; private set; } = new();
        public Dictionary<string, Dictionary<DateTime, double>> CleanPrices { get; private set; } = new();

        public Data() { }
        
        // Import CSV et nettoyage
        public void LoadAndCleanCsv(string csvPath)
        // Gere plusieurs formats de date, verifie les prix valides, ignore les lignes corrompues et
        // trie toutes les series par date
        {
            // Lecture des lignes du csv
            var rawLines = File.ReadAllLines(csvPath);

            if (rawLines.Length < 2)
                throw new Exception("CSV vide");

            // En-têtes : Date;AAPL;MSFT;GOOG (format)
            var header = rawLines[0].Split(';');
            // Recuperation des tickers
            Tickers = header.Skip(1).ToList();

            // Initialisation du dictionnaire
            foreach (var t in Tickers)
                CleanPrices[t] = new Dictionary<DateTime, double>();

            // Boucle sur les lignes de donnees
            foreach (var line in rawLines.Skip(1))
            {
                // Ignorer les lignes vides
                if (string.IsNullOrWhiteSpace(line)) continue;

                var cols = line.Split(';');
                // Nombre de colonnes incorrect
                if (cols.Length != Tickers.Count + 1) continue;

                // Parse date 
                DateTime date;
                if (!DateTime.TryParseExact(
                        cols[0],
                        new[] { "dd/MM/yyyy", "yyyy-MM-dd", "MM/dd/yyyy" },
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out date))
                    continue;

                date = date.Date;

                // Parse prices 
                bool valid = true;
                double[] parsed = new double[Tickers.Count];
                // Boucle sur les prix
                for (int i = 0; i < Tickers.Count; i++)
                {
                    // Verification que le prix est un double positif
                    // !double.TryParse empeche les lignes avec des valeurs vides, des virgules mal placees ...
                    // p<=0 evite les prix negatifs ou nuls
                    // double.IsNaN(p) evite les valeurs NaN
                    if (!double.TryParse(cols[i + 1], NumberStyles.Any, CultureInfo.InvariantCulture, out double p) 
                        || p <= 0 
                        || double.IsNaN(p))
                    {
                        valid = false;
                        break;
                    }
                    parsed[i] = p;
                }

                if (!valid) continue;
                // Ajout des prix nettoyes
                for (int i = 0; i < Tickers.Count; i++)
                    CleanPrices[Tickers[i]][date] = parsed[i];
            }

            // Tri des dictionnaires par date
            foreach (var t in Tickers)
                CleanPrices[t] = CleanPrices[t].OrderBy(x => x.Key).ToDictionary(x => x.Key, x => x.Value);

            Console.WriteLine($"CSV importé et nettoyé ({CleanPrices[Tickers[0]].Count} dates).");
        }

        // Import des donnees par Yahoo Finance API
        public async Task ImportDataFromYahooAsync(List<string> tickers, DateTime start, DateTime end)
        {
            Tickers = tickers;

            foreach (var t in tickers)
                CleanPrices[t] = new Dictionary<DateTime, double>();

            foreach (var ticker in tickers)
            {
                try
                {
                    // Import Yahoo Finance
                    var hist = await Yahoo.GetHistoricalAsync(ticker, start, end, Period.Daily);
                    foreach (var bar in hist)
                    {
                        var d = bar.DateTime.Date;
                        double close = (double)bar.Close;

                        if (close > 0 && !double.IsNaN(close))
                        {
                            CleanPrices[ticker][d] = close;
                        }
                    }

                    // Tri par ordre chronologique
                    CleanPrices[ticker] = CleanPrices[ticker]
                        .OrderBy(x => x.Key)
                        .ToDictionary(x => x.Key, x => x.Value);

                    Console.WriteLine($"{ticker}: {CleanPrices[ticker].Count} points importés.");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Erreur Yahoo pour {ticker}: {ex.Message}");
                }
            }
        }


        // Export des donnees nettoyees vers CSV
        public void ExportToCsv(string path)
        {
            using var w = new StreamWriter(path);
            // Header
            w.WriteLine("Date," + string.Join(",", Tickers));
            // on suppose que les series ont les memes dates
            var allDates = CleanPrices[Tickers[0]].Keys.ToList();

            foreach (var d in allDates)
            {
                var row = new List<string> { d.ToString("yyyy-MM-dd") };
                foreach (var t in Tickers)
                    // Ajout des prix
                    row.Add(CleanPrices[t][d].ToString(CultureInfo.InvariantCulture));

                w.WriteLine(string.Join(",", row));
            }
        }

        // Convertit les données → Stock (utilisé par Market)
        public Stock ToStock(string ticker)
        {
            // Verifie que le ticker existe
            if (!CleanPrices.ContainsKey(ticker))
                throw new Exception($"Ticker inconnu: {ticker}");
            // Crée un Stock et remplit les prix historiques
            var s = new Stock(ticker);
            foreach (var kvp in CleanPrices[ticker])
                s.HistoricalPrices[kvp.Key] = kvp.Value;
            return s;
        }
    }
}
