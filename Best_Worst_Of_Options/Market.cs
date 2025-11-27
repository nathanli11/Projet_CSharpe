using System;
using System.Collections.Generic;
using System.Linq;

namespace Best_Worst_Of_Options
{
    public class Market
    // Classe qui represente le marche avec plusieurs actions
    {
        // Stocke les sous jacents par ticker
        public Dictionary<string, Stock> Stocks { get; } = new();

        // Constructeur qui recoit un objet Data nettoye et converti chaque ticker en stock
        public Market(Data data)
        {
            // Boucle sur les tickers
            foreach (var ticker in data.Tickers)
            {
                // Conversion Data -> Stock
                Stocks[ticker] = data.ToStock(ticker);
            }
        }
        // Acces par ticker (permet d ecrire market["AAPL"] pour obtenir l action Apple)
        // au lieu de market.Stocks["AAPL"]
        public Stock this[string ticker] => Stocks[ticker];

        public List<Stock> GetStocks(IEnumerable<string>? tickers = null)
        // Methode pour avoir les tickers
        {
            // Si aucun ticker n est fourni → on prend tout
            if (tickers == null || !tickers.Any())
                return Stocks.Values.ToList();

            // Sinon on filtre
            return tickers
                .Where(t => Stocks.ContainsKey(t))
                .Select(t => Stocks[t])
                .ToList();
        }

        // Affiche un resume des donnees du marche - purement informatif
        public void ShowMarketData()
        {
            // Boucle sur les actions
            foreach (var kv in Stocks)
            {
                var stock = kv.Value;
                // Pas de donnees
                if (stock.HistoricalPrices.Count == 0)
                {
                    Console.WriteLine($"Ticker: {kv.Key}: <Aucune donnée>");
                    continue;
                }
                // Dernier prix observe
                var last = stock.HistoricalPrices.MaxBy(p => p.Key);

                Console.WriteLine(
                    $"Ticker: {kv.Key}, Data Points: {stock.HistoricalPrices.Count}, " +
                    $"Last Price: {last.Value:F2} (Date: {last.Key:yyyy-MM-dd})"
                );
            }
        }
    }
}
