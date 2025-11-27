using Microsoft.VisualStudio.TestTools.UnitTesting;
using Best_Worst_Of_Options;
using System;
using System.Collections.Generic;

namespace Test_Best_Worst_Of
{
    [TestClass]
    public class TestStock
    {
        // 1. GetSpot doit retourner le dernier prix avant la date donnee
        [TestMethod]
        public void GetSpot_ShouldReturnLastPriceBeforeDate()
        {
            // Creation d un stock avec des prix historiques
            var s = new Stock("AAPL");
            s.HistoricalPrices = new Dictionary<DateTime, double>
            {
                { new DateTime(2023,1,1), 100 },
                { new DateTime(2023,1,2), 105 },
                { new DateTime(2023,1,3), 110 }
            };
            // Test pour la date du 2023-01-03
            double spot = s.GetSpot(new DateTime(2023,1,2));
            Assert.AreEqual(105, spot);
        }

        // 2. Verification que GetSpot fonctionne si les dates ne sont pas triees
        // Cela garantit que GetSport trie les dates et ne depend pas de l ordre du dictionnaire
        [TestMethod]
        public void GetSpot_ShouldHandleUnsortedDates()
        {
            // Creation d un stock avec des prix historiques non tries
            var s = new Stock("AAPL");
            s.HistoricalPrices = new Dictionary<DateTime, double>
            {
                { new DateTime(2023,1,3), 110 },
                { new DateTime(2023,1,1), 100 },
                { new DateTime(2023,1,2), 105 }
            };
            // Test pour la date du 2023-01-03
            double spot = s.GetSpot(new DateTime(2023,1,3));
            Assert.AreEqual(110, spot);
        }

        // 3. GetSpot doit lancer une exception si aucune date n est anterieure a la date donnee
        [TestMethod]
        [ExpectedException(typeof(InvalidOperationException))]
        public void GetSpot_ShouldThrowIfNoData()
        {
            // Creation d un stock sans prix historiques
            var s = new Stock("AAPL");
            s.HistoricalPrices = new Dictionary<DateTime, double>();
            // Appel de GetSpot doit lancer une exception
            _ = s.GetSpot(new DateTime(2023,1,1));
        }
    }
}
