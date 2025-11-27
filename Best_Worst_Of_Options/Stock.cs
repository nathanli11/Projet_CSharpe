using System.Xml;
using CsvHelper;

namespace Best_Worst_Of_Options;

public class Stock
// Classe qui represente un sous jacent avec un ticker et une serie historique de prix
{
    public string Ticker { get; }
    public Dictionary<DateTime, double> HistoricalPrices { get; set;}
    
    // Constructeur de la classe Stock
    // Initialise le ticker et la serie historique de prix
    public Stock(string ticker)
    {
        Ticker = ticker;
        HistoricalPrices = [];
    }

    public double GetSpot(DateTime date)
    // Recupere le prix du sous jacent a une date donnee
    {
        return HistoricalPrices
            .Where(h => h.Key <= date)
            .OrderBy(h => h.Key)
            .Last()
            .Value;
    }
}