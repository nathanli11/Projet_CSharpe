namespace Best_Worst_Of_Options;

public class Call : Option
// Classe qui herite de Option et qui represente un call
{
    // Constructeur de la classe Call
    public Call(
        List<Stock> underlyings, double strike,
        DateTime pricingDate, DateTime maturityDate,
        PayoffType payoffType, double rate)
        : base(underlyings, strike, pricingDate, maturityDate, payoffType, rate)
    {
    }
    // Methode qui calcule le payoff
    protected override double PayoffFromUnderlying(double S)
    {
        return Math.Max(S - Strike, 0.0);
    }
}