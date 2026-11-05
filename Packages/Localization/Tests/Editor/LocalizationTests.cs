using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Localization.Tests
{
    public class LocalizationTests
    {
        private GameObject testObject;
        private LocalizationManager manager;

        [SetUp]
        public void SetUp()
        {
            testObject = new GameObject("TestLocalizationManager");
            manager = testObject.AddComponent<LocalizationManager>();
        }

        [TearDown]
        public void TearDown()
        {
            if (testObject != null)
            {
                Object.DestroyImmediate(testObject);
            }
        }

        [Test]
        public void AvailableLanguages_RegistersAll47Languages()
        {
            var languages = manager.GetAvailableLanguages();
            Assert.AreEqual(47, languages.Count, "System should support exactly 47 predefined languages.");
        }

        [Test]
        public void FallbackChain_ResolvesEnglishAndBase()
        {
            var csv = new TextAsset("[HEADER],[ID],[BASE],[EN],[PT]\n" +
                                    "demo,greeting,Hello Base,Hello English,\n" +
                                    "demo,baseonly,Base Only,,\n");

            manager.Initialize(csv, LocalizationManager.GameLanguage.PT);

            // PT is empty -> falls back to EN
            Assert.AreEqual("Hello English", LocalizationManager.Get("greeting"), "Blank PT cell should fall back to English.");

            // Both PT and EN empty -> falls back to BASE
            Assert.AreEqual("Base Only", LocalizationManager.Get("baseonly"), "Blank English cell should fall back to Base.");

            Object.DestroyImmediate(csv);
        }

        [Test]
        public void ParametricFormatting_FormatsPositionalArguments()
        {
            var csv = new TextAsset("[HEADER],[ID],[BASE],[EN],[PT]\n" +
                                    "demo,score,Score: {0},Score: {0},Pontos: {0}\n");

            manager.Initialize(csv, LocalizationManager.GameLanguage.EN);
            Assert.AreEqual("Score: 100", LocalizationManager.Get("score", 100));

            manager.SetLanguage(LocalizationManager.GameLanguage.PT);
            Assert.AreEqual("Pontos: 100", LocalizationManager.Get("score", 100));

            Object.DestroyImmediate(csv);
        }

        [Test]
        public void MissingKey_ReturnsBracketedIdentifierWithoutCrashing()
        {
            var csv = new TextAsset("[HEADER],[ID],[BASE],[EN],[PT]\n" +
                                    "demo,known,Test,Test,Teste\n");

            manager.Initialize(csv, LocalizationManager.GameLanguage.EN);

            string missing = LocalizationManager.Get("non_existent_key");
            Assert.AreEqual("[non_existent_key]", missing, "Missing keys should return [id] as a safe visible indicator.");

            string nullResult = LocalizationManager.Get(null);
            Assert.AreEqual("[]", nullResult, "Null keys should be handled safely.");

            Object.DestroyImmediate(csv);
        }

        [Test]
        public void CsvParser_HandlesEscapedQuotesAndCommas()
        {
            var csv = new TextAsset("[HEADER],[ID],[BASE],[EN],[PT]\n" +
                                    "demo,quote_comma,\"Hello, \"\"World\"\"!\",\"Hello, \"\"World\"\"!\",\"Olá, \"\"Mundo\"\"!\"\n");

            manager.Initialize(csv, LocalizationManager.GameLanguage.EN);
            string result = LocalizationManager.Get("quote_comma");

            Assert.IsTrue(result.Contains(","), "Commas inside quoted fields should be preserved.");
            Assert.IsTrue(result.Contains("\"World\""), "Escaped double-quotes should resolve to single quotes.");

            Object.DestroyImmediate(csv);
        }
    }
}
