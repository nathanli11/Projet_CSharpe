using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Best_Worst_Of_Options
{
    /// <summary>
    /// Gère un portefeuille de réplication delta-hedgé :
    /// - vend l'option (position short)
    /// - hedging via les sous jacents (delta hedging)
    /// - gestion d une poche cash
    /// - rebalancement périodique dynamique
    /// - export des valeurs / PnL dans un CSV
    /// </summary>
    public class PortfolioReplication
    {
        public Option Option { get; }
        public double Notional { get; }
        // Valeur du portefeuille à la date t-1 (pour le PnL)
        private double? lastPortfolioValue = null;
        // Quantites detenus par sous-jacent
        public Dictionary<Stock, double> CurrentPositions { get; private set; }
        // Poche cash (peut être négative si emprunt)
        public double Cash { get; private set; }
        // derniere date de mise à jour (pour accrual du cash)
        private DateTime? lastUpdateDate;
        public double Rate => Option.Rate;
        // Constructeur
        public PortfolioReplication(Option option, double notional = 1.0)
        {
            Option = option ?? throw new ArgumentNullException(nameof(option));
            Notional = notional;
            // Aucune action detenue au depart
            CurrentPositions = option.Underlyings.ToDictionary(s => s, s => 0.0);
            // Cash initial nul
            Cash = 0.0;
            lastUpdateDate = null;
        }

        // Initialisation du portefeuille hedge a t = t0
        public void InitializeHedgedPortfolio(DateTime startDate, int nbSimulations = 10000)
        {
            // Date de pricing pour obtenir les bons S0
            Option.PricingDate = startDate;

            // Prix initial de l option
            double optionPrice = Option.Price(nbSimulations);

            // Deltas initiaux
            var deltas = Greeks.DeltaVector(Option, nbSimulations);

            // Achat des quantites delta
            double hedgeCost = 0.0;
            foreach (var s in Option.Underlyings)
            {
                double qty = deltas[s] * Notional;
                CurrentPositions[s] = qty;

                double spot = s.GetSpot(startDate);
                // Cout d achat des actions
                hedgeCost += qty * spot;
            }

            // Cash = prix option - cout du hedge
            Cash = optionPrice * Notional - hedgeCost;

            // Valeur initiale du portefeuille (cash + actions)
            double initialValue = Cash + hedgeCost;
            lastPortfolioValue = initialValue;

            // Date d initialisation pour le cash
            lastUpdateDate = startDate.Date;

            string optionType = Option switch
            {
                Call => "Call",
                Put  => "Put",
                _    => "Option inconnue"
            };

            // Affichage + information
            Console.WriteLine($"=== Initialisation du portefeuille hedge pour {optionType} - {Option.PayoffType} ===");
            Console.WriteLine($"Date               : {startDate:yyyy-MM-dd}");
            Console.WriteLine($"Prix option        : {optionPrice:F6}");
            Console.WriteLine($"Coût hedge initial : {hedgeCost:F6}");
            Console.WriteLine($"Cash initial       : {Cash:F6}");
            Console.WriteLine($"Valeur initiale    : {initialValue:F6}");
        }

        // cash(t) = cash(t-1) * exp(r * dt)
        private void AccrueCash(DateTime newDate)
        {
            // Si premiere mise à jour, on initialise la date
            if (lastUpdateDate == null)
            {
                lastUpdateDate = newDate.Date;
                return;
            }
            // Sinon, on actualise le cash
            var days = (newDate.Date - lastUpdateDate.Value).TotalDays;
            if (days <= 0) return;
            // Convertir jours en annees (252 jours de trading)
            double dt = days / 252.0;
            // Actualisation continue
            Cash *= Math.Exp(Rate * dt);
            lastUpdateDate = newDate.Date;
        }

        /// <summary>
        /// Rebalancement du portefeuille :
        /// - accrual du cash jusqu'a 'date'
        /// - MAJ la date de pricing
        /// - recalcule les deltas
        /// - positions sur les actions correspondantes
        /// - MAJ la poche cash
        /// Renvoie les ordres effectues.
        /// </summary>
        public Dictionary<Stock, double> Rebalance(DateTime date, int nbSimulations = 10000)
        {
            // Actualisation du cash
            AccrueCash(date);
            // MAJ de la date de pricing
            Option.PricingDate = date;
            // nouveaux  deltas cibles
            var targetDeltas = Greeks.DeltaVector(Option, nbSimulations);
            var orders = new Dictionary<Stock, double>();

            // Ajustement des quantites
            foreach (var s in Option.Underlyings)
            {
                double currentQty = CurrentPositions[s];
                double targetQty = targetDeltas[s] * Notional;
                double diff = targetQty - currentQty;

                if (Math.Abs(diff) < 1e-12)
                    continue;

                orders[s] = diff;

                // Achat ou vente au spot courant
                double spot = s.GetSpot(date);
                Cash -= diff * spot;

                CurrentPositions[s] = targetQty;
            }

            return orders;
        }

        // Simplification : renvoie le portefeuille de réplication après rebalancement
        public Dictionary<Stock, double> GetReplicationPortfolio(
            DateTime rebalancingDate,
            int nbSimulations = 10000)
        {
            Rebalance(rebalancingDate, nbSimulations);
            return new Dictionary<Stock, double>(CurrentPositions);
        }

        // Valeur totale du portefeuille a une date donnee
        // Value(t) = Cash(t) + sum(qty_i * S_i(t))
        public double GetPortfolioValue(DateTime date)
        {
            AccrueCash(date);

            double value = Cash;

            foreach (var s in Option.Underlyings)
            {
                double spot = s.GetSpot(date);
                double qty = CurrentPositions[s];
                value += qty * spot;
            }
            return value;
        }

        // Etat complet du portefeuille a une date donnee
        // Renvoie un dictionnaire avec cash, value, spots, qty, deltas
        public Dictionary<string, double> GetPortfolioState(
            DateTime date,
            int nbSimulations = 10000)
        {
            AccrueCash(date);

            // Spots courants
            var spots = new Dictionary<Stock, double>();
            foreach (var s in Option.Underlyings)
                spots[s] = s.GetSpot(date);

            // Deltas courants
            Option.PricingDate = date;
            var deltas = Greeks.DeltaVector(Option, nbSimulations);

            // Valeur du portefeuille
            double value = Cash;
            foreach (var s in Option.Underlyings)
                value += CurrentPositions[s] * spots[s];

            // Construction du dictionnaire retourne
            var dict = new Dictionary<string, double>
            {
                ["cash"] = Cash,
                ["value"] = value
            };

            foreach (var s in Option.Underlyings)
            {
                string t = s.Ticker;
                dict[$"{t}_spot"]  = spots[s];
                dict[$"{t}_qty"]   = CurrentPositions[s];
                dict[$"{t}_delta"] = deltas[s];
            }
            return dict;
        }

        // Export CSV avec le cash, la valeur du ptf, PnL, prix de l option, erreur de hedging, qty/spot/delta par actif
        public void ExportPortfolioStateWithPnLToCsv(DateTime date, string csvPath, int nbSimulations = 10000)
        {
            // Rebalance (met à jour cash + positions) a la date t
            Rebalance(date, nbSimulations);

            // Valeur (cash, value, spots, qty, delta)
            var state = GetPortfolioState(date, nbSimulations);

            double portfolioValue = state["value"];

            // PnL = Value(t) - Value(t-1)
            double pnl = 0.0;
            if (lastPortfolioValue != null)
                pnl = portfolioValue - lastPortfolioValue.Value;

            lastPortfolioValue = portfolioValue;

            // Prix theorique de l option (erreur de hedge)
            Option.PricingDate = date;
            double optionPrice = Option.Price(nbSimulations);
            double hedgeError = portfolioValue - optionPrice;

            bool writeHeader = !File.Exists(csvPath);

            using var w = new StreamWriter(csvPath, append: true);
            // Header si fichier nouveau
            if (writeHeader)
            {
                var header = new List<string> { "Date", "Cash", "Value", "PnL", "OptionPrice", "HedgeError" };

                foreach (var s in Option.Underlyings)
                {
                    string t = s.Ticker;
                    header.Add($"{t}_spot");
                    header.Add($"{t}_qty");
                    header.Add($"{t}_delta");
                }
                w.WriteLine(string.Join(",", header));
            }
            // Ligne de donnees
            var row = new List<string>
            {
                date.ToString("yyyy-MM-dd"),
                state["cash"].ToString(CultureInfo.InvariantCulture),
                state["value"].ToString(CultureInfo.InvariantCulture),
                pnl.ToString(CultureInfo.InvariantCulture),
                optionPrice.ToString(CultureInfo.InvariantCulture),
                hedgeError.ToString(CultureInfo.InvariantCulture)
            };

            foreach (var s in Option.Underlyings)
            {
                string t = s.Ticker;
                row.Add(state[$"{t}_spot"].ToString(CultureInfo.InvariantCulture));
                row.Add(state[$"{t}_qty"].ToString(CultureInfo.InvariantCulture));
                row.Add(state[$"{t}_delta"].ToString(CultureInfo.InvariantCulture));
            }
            w.WriteLine(string.Join(",", row));
        }
    }
}
