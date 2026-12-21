using System.Linq;
using NUnit.Framework;
using UnityEditor;

/** Варианты запуска: в Production тестовые юниты (без эпохи) не попадают в базу конфигов. */
public sealed class LaunchModeTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    [Test]
    public void ProductionExcludesDebugUnits() {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        Assert.IsNotNull(db);
        try {
            db.RebuildCache(true);
            var debugUnits = db.All<UnitConfig>().Count(u => u.epoch == null);
            if (debugUnits == 0) Assert.Ignore("В базе нет тестовых юнитов (запустите генератор)");
            var shopUnit = db.GetConfig<UnitConfig>(db.Epoches[0], EntityType.Type1);

            db.RebuildCache(false);
            Assert.IsFalse(db.IncludesDebugConfigs);
            Assert.AreEqual(0, db.All<UnitConfig>().Count(u => u.epoch == null), "Тестовые юниты в Production");
            Assert.AreEqual(shopUnit, db.GetConfig<UnitConfig>(db.Epoches[0], EntityType.Type1), "Игровые юниты на месте");
        } finally {
            db.RebuildCache(true);
        }
    }
}
