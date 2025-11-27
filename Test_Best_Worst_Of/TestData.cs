using Microsoft.VisualStudio.TestTools.UnitTesting;
using Best_Worst_Of_Options;
using System;
using System.IO;
using System.Linq;

namespace Test_Best_Worst_Of
{
    [TestClass]
    public class TestData
    {
        // Génération d un fichier CSV temporaire pour pouvoir effectuer les tests
        private string CreateTempCsv(string content)
        {
            // Fichier vide
            string path = Path.GetTempFileName();
            // Écriture du contenu
            File.WriteAllText(path, content);
            // Retour du chemin
            return path;
        }

        // 1) CSV simple : 2 lignes valides
        // - verification que Data.LoadAndCleanCsv charge bien les prix
        // - Verification que les dates et les valeurs sont stockees correctement
        // - Verificationn qu il n y a pas de nettoyage inutile
        [TestMethod]
        public void LoadAndCleanCsv_ShouldLoadSimpleCsv()
        {
            // Creation du contenu CSV
            string csv = 
                "Date;AAPL;MSFT\n" +
                "2023-01-01;100;200\n" +
                "2023-01-02;101;201\n";

            // Creation du fichier temporaire
            string path = CreateTempCsv(csv);

            // Instance de Data et chargement du CSV
            var data = new Data();
            data.LoadAndCleanCsv(path);

            // Verification des resultats
            // 2 dates pour APPL
            Assert.AreEqual(2, data.CleanPrices["AAPL"].Count);
            // Verification des valeurs
            Assert.AreEqual(100, data.CleanPrices["AAPL"][new DateTime(2023, 01, 01)]);
            Assert.AreEqual(101, data.CleanPrices["AAPL"][new DateTime(2023, 01, 02)]);
        }


        // 2) Lignes invalides ignorées
        // - Un prix <= 0 doit etre ignoré
        // - une date invalide doit etre ignoree
        // - une valeur non numerique doit etre ignoree
        [TestMethod]
        public void LoadAndCleanCsv_ShouldIgnoreInvalidRows()
        {
            // Creation du contenu CSV avec des lignes invalides
            string csv =
                "Date;AAPL\n" +
                "2023-01-01;100\n" +
                "2023-01-02;-1\n" +        // prix négatif
                "bad-date;150\n" +         // date invalide
                "2023-01-03;abc\n";        // prix non numérique

            // Creation du fichier temporaire
            string path = CreateTempCsv(csv);

            // Instance de Data et chargement du CSV
            var data = new Data();
            data.LoadAndCleanCsv(path);

            // On dit avoir uniquement une seule ligne valide
            Assert.AreEqual(1, data.CleanPrices["AAPL"].Count);
            // Verification que ce soit la bonne ligne (date existe)
            Assert.IsTrue(data.CleanPrices["AAPL"].ContainsKey(new DateTime(2023, 01, 01)));
        }


        // 3) Tri automatique des dates
        // - Trie des dates
        [TestMethod]
        public void LoadAndCleanCsv_ShouldSortDates()
        {
            // Creation du contenu CSV avec des dates dans le desordre
            string csv =
                "Date;AAPL\n" +
                "2023-01-03;103\n" +
                "2023-01-01;101\n" +
                "2023-01-02;102\n";

            // Creation du fichier temporaire
            string path = CreateTempCsv(csv);
            // Instance de Data et chargement du CSV
            var data = new Data();
            data.LoadAndCleanCsv(path);

            // Recuperation des dates triees
            var dates = data.CleanPrices["AAPL"].Keys.ToList();

            // ordre attendu
            CollectionAssert.AreEqual(
                new[] {
                    new DateTime(2023,1,1),
                    new DateTime(2023,1,2),
                    new DateTime(2023,1,3)
                },
                dates
            );
        }


        // 4) ToStock doit convertir correctement
        // Data.ToStock doit creer un stock avec le bon ticker + copier les prix dans HistoricalPrices

        [TestMethod]
        public void ToStock_ShouldConvertCleanPricesToStock()
        {
            // Creation du contenu CSV simple
            string csv =
                "Date;AAPL\n" +
                "2023-01-01;100\n";

            // Creation du fichier temporaire
            string path = CreateTempCsv(csv);

            // Instance de Data et chargement du CSV
            var data = new Data();
            data.LoadAndCleanCsv(path);

            // Conversion en Stock
            Stock s = data.ToStock("AAPL");

            // Verification du ticker et des prix
            Assert.AreEqual("AAPL", s.Ticker);
            Assert.AreEqual(100, s.HistoricalPrices[new DateTime(2023,01,01)]);
        }


        // 5) ToStock doit lever une exception si ticker inconnu
        [TestMethod]
        [ExpectedException(typeof(Exception))]
        public void ToStock_ShouldThrowIfTickerNotFound()
        {
            var data = new Data();
            data.ToStock("UNKNOWN");
        }


        // 6) ExportToCsv génère un fichier correct
        // - Fichier doit exister
        // - Entete correcte
        // - nb ligne correspond
        // - valeurs au bon format
        [TestMethod]
        public void ExportToCsv_ShouldCreateAValidFile()
        {
            // Creation du contenu CSV simple
            string csv =
                "Date;AAPL;MSFT\n" +
                "2023-01-01;100;200\n" +
                "2023-01-02;101;201\n";
            // Creation du fichier temporaire
            string path = CreateTempCsv(csv);
            // Instance de Data et chargement du CSV
            var data = new Data();
            data.LoadAndCleanCsv(path);

            // fichier CSV temporaire exporte
            string tempOut = Path.GetTempFileName();
            data.ExportToCsv(tempOut);
            // on relit le fichier exporte
            var lines = File.ReadAllLines(tempOut);
            // 3 lignes
            Assert.AreEqual(3, lines.Length);
            // header correct
            Assert.IsTrue(lines[0].StartsWith("Date,AAPL,MSFT"));
            // verif de la premiere ligne de donnees
            Assert.IsTrue(lines[1].Contains("2023-01-01"));
        }
    }
}
