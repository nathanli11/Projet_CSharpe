namespace Best_Worst_Of_Options;

// Enum pour le type de payoff
public enum PayoffType
{
    BestOf,
    WorstOf
}

public abstract class Option
// Classe abstraite qui represente une option
{
    public double Strike { get; }
    public DateTime PricingDate { get; set; }
    public DateTime MaturityDate { get; }

    public double TimeToMaturity
    {
        get
        {
            return (MaturityDate - PricingDate).TotalDays / 365.0;
        }
    }

    public double Rate { get; }
    public List<Stock> Underlyings { get; }
    public PayoffType PayoffType { get; }

    // Constructeur de la classe
    protected Option(
        List<Stock> underlyings,
        double strike,
        DateTime pricingDate,
        DateTime maturityDate,
        PayoffType payoffType,
        double rate)
    {
        // Gestion d erreurs possible si pas de sous jacent
        if (underlyings == null || !underlyings.Any())
            throw new ArgumentException("Il faut au moins un sous-jacent.");

        Underlyings = underlyings;
        Strike = strike;
        PricingDate = pricingDate;
        MaturityDate = maturityDate;
        PayoffType = payoffType;
        Rate = rate;
    }

    // Pricing Monte Carlo
    public double Price(int nbSimulations = 10000)
    {
        // Simulation de Monte Carlo multi actifs
        var paths = MonteCarlo.MonteCarloSimulations(
            Underlyings,
            PricingDate,
            MaturityDate,
            nbSimulations,
            Rate
        );
        // Recupere le dernier jour de chaque simulation
        int lastDay = paths[Underlyings[0]].GetLength(1) - 1;
        // Payoffs
        double[] payoffs = new double[nbSimulations];

        // Boucle sur les trajectoires
        for (int p = 0; p < nbSimulations; p++)
        {
            Dictionary<Stock, double> finalPrices = new();
            // Recupere les prix finaux de chaque sous jacent
            foreach (var s in Underlyings)
            {
                double finalPrice = paths[s][p, lastDay];
                finalPrices[s] = finalPrice;
            }
            // Calcul du payoff Best/Worst Of + Call/Put
            payoffs[p] = Payoff(finalPrices);
        }
        // Moyenne empirique des payoffs
        double meanPayoff = payoffs.Average();
        // Actualisation
        return meanPayoff * Math.Exp(-Rate * TimeToMaturity);
    }

    // Payoff (best of, worst of)
    public double Payoff(Dictionary<Stock, double> prices)
    {
        // Selection du Best-Of ou Worst-Of
        Stock selected = PayoffType == PayoffType.BestOf
            ? prices.OrderByDescending(p => p.Value).First().Key
            : prices.OrderBy(p => p.Value).First().Key;

        double S = prices[selected];

        // Appel au payoff call/put (défini dans Call ou Put)
        return PayoffFromUnderlying(S);
    }

    // Payoff à maturité (utilise les prix historiques)
    public double PayoffAtMaturity()
    {
        var realizedPrices = new Dictionary<Stock, double>();

        // Recuperation des prix observes a maturite
        foreach (var s in Underlyings)
            realizedPrices[s] = s.GetSpot(MaturityDate);

        // Reutilisation de Payoff 
        return Payoff(realizedPrices);
    }

    // Methode abstraite pour le payoff call/put
    protected abstract double PayoffFromUnderlying(double S);
}
