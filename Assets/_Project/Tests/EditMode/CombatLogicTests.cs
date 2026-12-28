using MaouSama.Core;
using NUnit.Framework;

namespace MaouSama.Tests
{
    /// <summary>Phase U2a : la logique pure du combat (temps de recharge, points de vie).</summary>
    public class CombatLogicTests
    {
        [Test]
        public void Un_temps_de_recharge_est_pret_au_depart_puis_bloque_apres_usage()
        {
            var cooldown = new Cooldown(3f);

            Assert.IsTrue(cooldown.IsReady);
            Assert.IsTrue(cooldown.TryUse());
            Assert.IsFalse(cooldown.IsReady);
            Assert.IsFalse(cooldown.TryUse(), "On ne doit pas pouvoir réutiliser pendant la recharge.");
            Assert.AreEqual(3f, cooldown.Remaining, 1e-6);
            Assert.AreEqual(0f, cooldown.Progress01, 1e-6);
        }

        [Test]
        public void Un_temps_de_recharge_se_recharge_avec_le_temps()
        {
            var cooldown = new Cooldown(3f);
            cooldown.TryUse();

            cooldown.Tick(1f);
            Assert.AreEqual(2f, cooldown.Remaining, 1e-6);
            Assert.AreEqual(1f / 3f, cooldown.Progress01, 1e-6);

            cooldown.Tick(5f);
            Assert.AreEqual(0f, cooldown.Remaining, 1e-6, "Ne descend jamais sous 0.");
            Assert.IsTrue(cooldown.IsReady);
            Assert.IsTrue(cooldown.TryUse());
        }

        [Test]
        public void Les_points_de_vie_ne_descendent_pas_sous_zero()
        {
            var health = new HealthPool(100);

            Assert.AreEqual(10, health.TakeDamage(10));
            Assert.AreEqual(90, health.Current);
            Assert.AreEqual(90, health.TakeDamage(500), "Seuls les PV restants sont retirés.");
            Assert.AreEqual(0, health.Current);
            Assert.IsTrue(health.IsDead);
        }

        [Test]
        public void Un_personnage_mort_ne_prend_plus_de_degats_et_peut_etre_restaure()
        {
            var health = new HealthPool(50);
            health.TakeDamage(50);

            Assert.AreEqual(0, health.TakeDamage(10));
            Assert.AreEqual(0, health.TakeDamage(-5), "Des dégâts négatifs ne soignent pas.");

            health.Restore();
            Assert.AreEqual(50, health.Current);
            Assert.IsFalse(health.IsDead);
            Assert.AreEqual(1f, health.Fraction, 1e-6);
        }
    }
}
