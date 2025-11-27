namespace Best_Worst_Of_Options;

public class Put : Option
// Methode qui herite de Option et qui represente un put
{
    // Constructeur de la classe
    public Put(
        List<Stock> underlyings, double strike,
        DateTime pricingDate, DateTime maturityDate,
        PayoffType payoffType, double rate)
        : base(underlyings, strike, pricingDate, maturityDate, payoffType, rate)
    {
    }
    // Methode qui calcule le payoff
    protected override double PayoffFromUnderlying(double S)
    {
        return Math.Max(Strike - S, 0.0);
    }
}