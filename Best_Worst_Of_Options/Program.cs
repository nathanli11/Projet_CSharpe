using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Globalization;  
using Best_Worst_Of_Options;


// -------------------------------------------------------------------
// Fichier principal pour tester les options Best-Of et Worst-Of à RUN
// -------------------------------------------------------------------




// Charger les donnees propres (CSV nettoye)
var data = new Data();
data.LoadAndCleanCsv("top100_marketcap_close_5y_stooq.csv");

// Construction du marche a partir des donnees propres
var market = new Market(data);

// Selection des sous-jacents ou tout ceux du csv si les tickers ne sont pas specifies
// Il suffit de commenter la liste pour avoir tous ceux du csv
var selectedTickers = new List<string>
{
    "NVDA", "AAPL", "GOOG", "MSFT", "AMZN", "AVGO", "META", "TSLA"
};
var underlyings = market.GetStocks(selectedTickers);

Console.WriteLine("Sous-jacents sélectionnés :");
foreach (var s in underlyings)
    Console.WriteLine(" - " + s.Ticker);

// Creation d'une option simple Best-Of
DateTime pricingDate = new DateTime(2025, 7, 1);
DateTime maturityDate = new DateTime(2025, 7, 11);

double strikeBest = 500.0;
double strikeWorst = 500.0;

var BestOfCall = new Call(
    underlyings,
    strike:strikeBest,
    pricingDate:pricingDate,
    maturityDate:maturityDate,
    payoffType:PayoffType.BestOf,
    rate:0.02
);

var WorstOfPut = new Put(
    underlyings,
    strike:strikeWorst,
    pricingDate:pricingDate,
    maturityDate:maturityDate,
    payoffType:PayoffType.WorstOf,
    rate:0.02
);

// Calcul du prix de l option via Monte Carlo
double bestOfCallPrice = BestOfCall.Price(10000);
double worstOfPutPrice = WorstOfPut.Price(10000);

Console.WriteLine($"Call Best-Of  (K={strikeBest}): {bestOfCallPrice:F6}");
Console.WriteLine($"Put  Worst-Of (K={strikeWorst}): {worstOfPutPrice:F6}");



// Test du portefeuille de replication
// Sous-jacent de reference = le premier
var refStock = BestOfCall.Underlyings[0];

// derniere date historique
DateTime lastHistoricalDate = refStock.HistoricalPrices.Keys.Max();

// Maturite effective = min(maturityDate, derniere date historique) pour se hedger
// ternaire
DateTime effectiveMaturity =
    (maturityDate < lastHistoricalDate) ? maturityDate : lastHistoricalDate;

// Liste des dates de hedge disponibles
var hedgeDates = refStock.HistoricalPrices.Keys
    .Where(d => d >= pricingDate && d <= effectiveMaturity)
    .OrderBy(d => d)
    .ToList();

var replicationEngine = new PortfolioReplication(BestOfCall, notional: 1.0);
replicationEngine.InitializeHedgedPortfolio(pricingDate, nbSimulations: 5000);

foreach (var date in hedgeDates)
{
    Console.WriteLine($"\n Rebalancement du {date:yyyy-MM-dd}");

    try
    {
        var portfolio = replicationEngine.GetReplicationPortfolio(date, nbSimulations: 5000);
        
        foreach (var kvp in portfolio)
            Console.WriteLine($" - {kvp.Key.Ticker} : quantite = {kvp.Value:F6}");
        
        var deltas = Greeks.DeltaVector(BestOfCall, 5000);
        Console.WriteLine("Vecteur des deltas estimes (poche action):");
        foreach (var d in deltas)
            Console.WriteLine($" - {d.Key.Ticker} : delta = {d.Value:F6}");

    }
    catch (Exception ex)
    {
        Console.WriteLine($" Erreur lors du hedge a {date:yyyy-MM-dd} : {ex.Message}");
    }
}

// Construction du moteur de backtesting
// var backtest = new BackTests(market);

// Test de neutralite du PnL sur 200 options
// var pnls = backtest.RunPnLNeutralityTest(
//     numberOfOptions: 200,
//     nbSimulations: 3000,
//     strikeLower: 0.9,
//     strikeUpper: 1.1,
//     csvPath: "results_PnL_Neutrality.csv"
// );

// Console.WriteLine("Moyenne PnL = " + pnls.Average());
