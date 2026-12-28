using System;
using System.Collections.Generic;

namespace MaouSama.Core
{
    public enum CombatEventType
    {
        ActionStarted,   // Side = qui agit, Action = HeroAction/BossAction
        Hit,             // Side = qui est touché
        Blocked,         // Side = qui a paré (le Roi Démon)
        Dodged,          // Side = qui a esquivé (le héros en dash)
        ProjectileFired, // Side = qui tire
        ProjectileGone,
        Stunned,         // Side = qui est étourdi
        Died,            // Side = qui est mort
    }

    /// <summary>Ce qui s'est passé pendant une image : sert à l'affichage (flash, sons) et aux statistiques.</summary>
    public struct CombatEvent
    {
        public CombatEventType Type;
        public Side Side;
        public AttackKind Kind;
        public int Damage;
        public int Action;
        public int ProjectileId;
    }

    /// <summary>L'état d'un combattant.</summary>
    public sealed class Fighter
    {
        public Side Side;
        public float X;
        public float Facing = 1f;
        public float HalfWidth;
        public HealthPool Health;

        public Phase Phase = Phase.Free;
        public float PhaseTime;

        /// <summary>Action en cours : un HeroAction ou un BossAction selon le camp.</summary>
        public int Action;

        public bool Invulnerable;
        public bool ParryActive;
        public float StunRemaining;
        public bool HasHit;
        public float DashDirection;

        // Héros : coup, dash, sort. Roi Démon : coup, sort, parade.
        public Cooldown StrikeCooldown;
        public Cooldown DashCooldown;
        public Cooldown SpellCooldown;
        public Cooldown ParryCooldown;

        public float Left => X - HalfWidth;
        public float Right => X + HalfWidth;
        public bool IsDead => Phase == Phase.Dead;
        public bool CanAct => Phase == Phase.Free;
    }

    public sealed class ProjectileState
    {
        public int Id;
        public Side Owner;
        public float X;
        public float Direction;
        public float Speed;
        public float HalfSize;
        public float Lifetime;
        public int Damage;
        public bool PassedTarget; // a traversé un héros invincible : ne le touchera plus
    }

    /// <summary>
    /// La simulation du combat, image par image, sans Unity.
    /// Vue de côté, sans saut : tout se passe sur l'axe X.
    /// Step() avance d'un pas de temps avec l'ordre du héros et celui du Roi Démon.
    /// Totalement déterministe : mêmes ordres → même combat.
    /// </summary>
    public sealed class CombatSim
    {
        public const float FixedDeltaTime = 1f / 60f;

        public CombatSettings Settings { get; }
        public Fighter Hero { get; private set; }
        public Fighter Boss { get; private set; }
        public List<ProjectileState> Projectiles { get; } = new List<ProjectileState>();
        public List<CombatEvent> Events { get; } = new List<CombatEvent>();

        public float Time { get; private set; }
        public bool IsOver { get; private set; }

        /// <summary>Le vainqueur, ou null si le combat n'est pas fini (ou nul au temps limite).</summary>
        public Side? Winner { get; private set; }

        private int nextProjectileId = 1;

        public CombatSim(CombatSettings settings)
        {
            Settings = settings ?? new CombatSettings();
            Reset();
        }

        public void Reset()
        {
            HeroSettings h = Settings.hero;
            BossSettings b = Settings.boss;

            Hero = new Fighter
            {
                Side = Side.Hero,
                X = Settings.arena.heroStartX,
                HalfWidth = h.halfWidth,
                Health = new HealthPool(h.maxHealth),
                StrikeCooldown = new Cooldown(h.strike.cooldown),
                DashCooldown = new Cooldown(h.dash.cooldown),
                SpellCooldown = new Cooldown(h.spell.cooldown),
                Action = (int)HeroAction.Idle,
            };
            Boss = new Fighter
            {
                Side = Side.Boss,
                X = Settings.arena.bossStartX,
                Facing = -1f,
                HalfWidth = b.halfWidth,
                Health = new HealthPool(b.maxHealth),
                StrikeCooldown = new Cooldown(b.strike.cooldown),
                SpellCooldown = new Cooldown(b.spell.cooldown),
                ParryCooldown = new Cooldown(b.parry.cooldown),
                Action = (int)BossAction.Idle,
            };
            Projectiles.Clear();
            Events.Clear();
            Time = 0f;
            IsOver = false;
            Winner = null;
        }

        /// <summary>Espace libre entre les deux corps (négatif s'ils se chevauchent).</summary>
        public float Gap => Math.Abs(Boss.X - Hero.X) - Hero.HalfWidth - Boss.HalfWidth;

        // ==================================================================
        //  Un pas de simulation
        // ==================================================================
        public void Step(float dt, HeroCommand heroCommand, BossAction bossCommand)
        {
            Events.Clear();
            if (IsOver) return;
            Time += dt;

            Tick(Hero, dt);
            Tick(Boss, dt);
            FaceEachOther();

            StepHero(dt, heroCommand);
            StepBoss(dt, bossCommand);
            StepProjectiles(dt);

            if (!IsOver && Time >= Settings.arena.timeLimit) IsOver = true;
        }

        private static void Tick(Fighter f, float dt)
        {
            f.PhaseTime += dt;
            f.StrikeCooldown?.Tick(dt);
            f.DashCooldown?.Tick(dt);
            f.SpellCooldown?.Tick(dt);
            f.ParryCooldown?.Tick(dt);
        }

        private void FaceEachOther()
        {
            float dx = Boss.X - Hero.X;
            if (Math.Abs(dx) > 0.01f)
            {
                if (!(Hero.Phase == Phase.Active && Hero.Action == (int)HeroAction.Dash)) Hero.Facing = Math.Sign(dx);
                Boss.Facing = -Math.Sign(dx);
            }
        }

        // ==================================================================
        //  Le héros
        // ==================================================================
        private void StepHero(float dt, HeroCommand command)
        {
            Fighter hero = Hero;
            HeroSettings s = Settings.hero;
            if (hero.IsDead) return;

            switch (hero.Phase)
            {
                case Phase.Free:
                    HeroFree(dt, command);
                    break;

                case Phase.Stunned:
                    hero.StunRemaining -= dt;
                    if (hero.StunRemaining <= 0f) Enter(hero, Phase.Free);
                    break;

                default:
                    switch ((HeroAction)hero.Action)
                    {
                        case HeroAction.Strike: HeroStrike(s.strike); break;
                        case HeroAction.Dash: HeroDash(dt, s.dash); break;
                        case HeroAction.Spell: HeroSpell(s); break;
                        default: Enter(hero, Phase.Free); break;
                    }
                    break;
            }
        }

        private void HeroFree(float dt, HeroCommand command)
        {
            Fighter hero = Hero;
            HeroSettings s = Settings.hero;

            switch (command.Action)
            {
                case HeroAction.Strike when hero.StrikeCooldown.TryUse():
                    StartAction(hero, (int)HeroAction.Strike, Phase.Windup);
                    return;

                case HeroAction.Dash when hero.DashCooldown.TryUse():
                    hero.DashDirection = command.Direction != 0 ? Math.Sign(command.Direction) : hero.Facing;
                    hero.Invulnerable = true;
                    StartAction(hero, (int)HeroAction.Dash, Phase.Active);
                    return;

                case HeroAction.Spell when hero.SpellCooldown.TryUse():
                    StartAction(hero, (int)HeroAction.Spell, Phase.Windup);
                    return;

                case HeroAction.MoveLeft:
                case HeroAction.MoveRight:
                    float direction = command.Action == HeroAction.MoveLeft ? -1f : 1f;
                    Walk(hero, direction, s.moveSpeed * dt);
                    SetMovement(hero, (int)command.Action);
                    return;

                default: // Idle, ou attaque pas encore rechargée
                    SetMovement(hero, (int)HeroAction.Idle);
                    return;
            }
        }

        private void HeroStrike(AttackSettings a)
        {
            Fighter hero = Hero;
            if (hero.Phase == Phase.Windup && hero.PhaseTime >= a.windup) Enter(hero, Phase.Active);

            if (hero.Phase == Phase.Active)
            {
                if (!hero.HasHit && Overlaps(FrontReach(hero, a.range), Body(Boss)))
                {
                    hero.HasHit = true;
                    ApplyHit(Boss, hero, AttackKind.Strike, a.damage);
                }
                if (hero.Phase == Phase.Active && hero.PhaseTime >= a.active) Enter(hero, Phase.Recovery);
            }
            else if (hero.Phase == Phase.Recovery && hero.PhaseTime >= a.recovery)
            {
                Enter(hero, Phase.Free);
            }
        }

        private void HeroDash(float dt, AttackSettings a)
        {
            Fighter hero = Hero;
            if (hero.Phase == Phase.Active)
            {
                hero.X = ClampX(hero.X + hero.DashDirection * a.range / Math.Max(a.active, 0.01f) * dt, hero.HalfWidth);

                if (!hero.HasHit && Overlaps(Body(hero), Body(Boss)))
                {
                    hero.HasHit = true;
                    ApplyHit(Boss, hero, AttackKind.Dash, a.damage);
                    if (hero.Phase != Phase.Active) return; // paré : étourdi
                }

                if (hero.PhaseTime >= a.active)
                {
                    hero.Invulnerable = false;
                    PushOutOfBoss(hero.DashDirection);
                    Enter(hero, Phase.Recovery);
                }
            }
            else if (hero.Phase == Phase.Recovery && hero.PhaseTime >= a.recovery)
            {
                Enter(hero, Phase.Free);
            }
        }

        private void HeroSpell(HeroSettings s)
        {
            Fighter hero = Hero;
            if (hero.Phase == Phase.Windup && hero.PhaseTime >= s.spell.windup)
            {
                Fire(hero, s.spell.damage, s.spellProjectile);
                Enter(hero, Phase.Recovery);
            }
            else if (hero.Phase == Phase.Recovery && hero.PhaseTime >= s.spell.recovery)
            {
                Enter(hero, Phase.Free);
            }
        }

        /// <summary>Après un dash : si le héros s'est arrêté dans le Roi Démon, il ressort de l'autre côté (ou revient, contre un mur).</summary>
        private void PushOutOfBoss(float preferredDirection)
        {
            float minDistance = Hero.HalfWidth + Boss.HalfWidth + 0.05f;
            if (Math.Abs(Hero.X - Boss.X) >= minDistance) return;

            float through = Boss.X + preferredDirection * minDistance;
            float back = Boss.X - preferredDirection * minDistance;
            Hero.X = Math.Abs(ClampX(through, Hero.HalfWidth) - through) < 0.001f ? through : ClampX(back, Hero.HalfWidth);
        }

        // ==================================================================
        //  Le Roi Démon
        // ==================================================================
        private void StepBoss(float dt, BossAction command)
        {
            Fighter boss = Boss;
            BossSettings s = Settings.boss;
            if (boss.IsDead) return;

            if (boss.Phase == Phase.Free)
            {
                BossFree(dt, command);
                return;
            }

            switch ((BossAction)boss.Action)
            {
                case BossAction.Strike:
                    if (boss.Phase == Phase.Windup && boss.PhaseTime >= s.strike.windup) Enter(boss, Phase.Active);
                    if (boss.Phase == Phase.Active)
                    {
                        if (!boss.HasHit && Overlaps(FrontReach(boss, s.strike.range), Body(Hero)))
                        {
                            boss.HasHit = true;
                            ApplyHit(Hero, boss, AttackKind.Strike, s.strike.damage);
                        }
                        if (boss.PhaseTime >= s.strike.active) Enter(boss, Phase.Recovery);
                    }
                    else if (boss.Phase == Phase.Recovery && boss.PhaseTime >= s.strike.recovery) Enter(boss, Phase.Free);
                    break;

                case BossAction.Spell:
                    if (boss.Phase == Phase.Windup && boss.PhaseTime >= s.spell.windup)
                    {
                        Fire(boss, s.spell.damage, s.spellProjectile);
                        Enter(boss, Phase.Recovery);
                    }
                    else if (boss.Phase == Phase.Recovery && boss.PhaseTime >= s.spell.recovery) Enter(boss, Phase.Free);
                    break;

                case BossAction.Parry:
                    if (boss.Phase == Phase.Active && boss.PhaseTime >= s.parry.active)
                    {
                        boss.ParryActive = false;
                        Enter(boss, Phase.Recovery);
                    }
                    else if (boss.Phase == Phase.Recovery && boss.PhaseTime >= s.parry.recovery) Enter(boss, Phase.Free);
                    break;

                default:
                    Enter(boss, Phase.Free);
                    break;
            }
        }

        private void BossFree(float dt, BossAction command)
        {
            Fighter boss = Boss;
            BossSettings s = Settings.boss;

            switch (command)
            {
                case BossAction.Strike when boss.StrikeCooldown.TryUse():
                    StartAction(boss, (int)BossAction.Strike, Phase.Windup);
                    return;
                case BossAction.Spell when boss.SpellCooldown.TryUse():
                    StartAction(boss, (int)BossAction.Spell, Phase.Windup);
                    return;
                case BossAction.Parry when boss.ParryCooldown.TryUse():
                    boss.ParryActive = true;
                    StartAction(boss, (int)BossAction.Parry, Phase.Active);
                    return;
                case BossAction.Approach:
                    Walk(boss, boss.Facing, s.moveSpeed * dt);
                    SetMovement(boss, (int)BossAction.Approach);
                    return;
                case BossAction.Retreat:
                    Walk(boss, -boss.Facing, s.moveSpeed * dt);
                    SetMovement(boss, (int)BossAction.Retreat);
                    return;
                default:
                    SetMovement(boss, (int)BossAction.Idle);
                    return;
            }
        }

        // ==================================================================
        //  Projectiles
        // ==================================================================
        private void Fire(Fighter shooter, int damage, ProjectileSettings p)
        {
            var projectile = new ProjectileState
            {
                Id = nextProjectileId++,
                Owner = shooter.Side,
                X = shooter.X + shooter.Facing * (shooter.HalfWidth + p.halfSize),
                Direction = shooter.Facing,
                Speed = p.speed,
                HalfSize = p.halfSize,
                Lifetime = p.lifetime,
                Damage = damage,
            };
            Projectiles.Add(projectile);
            Events.Add(new CombatEvent { Type = CombatEventType.ProjectileFired, Side = shooter.Side, ProjectileId = projectile.Id, Kind = AttackKind.Spell });
        }

        private void StepProjectiles(float dt)
        {
            for (int i = Projectiles.Count - 1; i >= 0; i--)
            {
                ProjectileState p = Projectiles[i];
                p.X += p.Direction * p.Speed * dt;
                p.Lifetime -= dt;

                Fighter target = p.Owner == Side.Hero ? Boss : Hero;
                Fighter shooter = p.Owner == Side.Hero ? Hero : Boss;
                bool remove = p.Lifetime <= 0f || p.X < Settings.arena.minX || p.X > Settings.arena.maxX;

                if (!remove && !p.PassedTarget && !target.IsDead && Overlaps((p.X - p.HalfSize, p.X + p.HalfSize), Body(target)))
                {
                    if (ApplyHit(target, shooter, AttackKind.Spell, p.Damage) == CombatEventType.Dodged) p.PassedTarget = true;
                    else remove = true;
                }

                if (remove)
                {
                    Projectiles.RemoveAt(i);
                    Events.Add(new CombatEvent { Type = CombatEventType.ProjectileGone, Side = p.Owner, ProjectileId = p.Id });
                }
            }
        }

        // ==================================================================
        //  Toucher
        // ==================================================================

        /// <summary>Applique un coup : parade (Roi Démon, hors sorts) → bloqué ; invincible → esquivé ; sinon dégâts.</summary>
        private CombatEventType ApplyHit(Fighter target, Fighter attacker, AttackKind kind, int damage)
        {
            if (target.ParryActive && kind != AttackKind.Spell)
            {
                // Paré ! Le héros est étourdi, le Roi Démon est aussitôt libre de riposter.
                target.ParryActive = false;
                Enter(target, Phase.Free);
                Events.Add(new CombatEvent { Type = CombatEventType.Blocked, Side = target.Side, Kind = kind });

                attacker.Invulnerable = false;
                if (attacker.Side == Side.Hero) PushOutOfBoss(-attacker.Facing);
                attacker.StunRemaining = Settings.boss.parryStun;
                Enter(attacker, Phase.Stunned);
                Events.Add(new CombatEvent { Type = CombatEventType.Stunned, Side = attacker.Side, Kind = kind });
                return CombatEventType.Blocked;
            }

            if (target.Invulnerable)
            {
                Events.Add(new CombatEvent { Type = CombatEventType.Dodged, Side = target.Side, Kind = kind });
                return CombatEventType.Dodged;
            }

            int applied = target.Health.TakeDamage(damage);
            Events.Add(new CombatEvent { Type = CombatEventType.Hit, Side = target.Side, Kind = kind, Damage = applied });

            if (target.Health.IsDead)
            {
                target.Phase = Phase.Dead;
                target.ParryActive = false;
                target.Invulnerable = false;
                Events.Add(new CombatEvent { Type = CombatEventType.Died, Side = target.Side });
                IsOver = true;
                Winner = attacker.Side;
            }
            return CombatEventType.Hit;
        }

        // ==================================================================
        //  Outils
        // ==================================================================
        private void StartAction(Fighter f, int action, Phase phase)
        {
            f.Action = action;
            f.HasHit = false;
            Enter(f, phase);
            Events.Add(new CombatEvent { Type = CombatEventType.ActionStarted, Side = f.Side, Action = action });
        }

        /// <summary>Déplacement (ou immobilité) : on ne signale que les changements.</summary>
        private void SetMovement(Fighter f, int action)
        {
            if (f.Action == action) return;
            f.Action = action;
            Events.Add(new CombatEvent { Type = CombatEventType.ActionStarted, Side = f.Side, Action = action });
        }

        private static void Enter(Fighter f, Phase phase)
        {
            f.Phase = phase;
            f.PhaseTime = 0f;
        }

        /// <summary>Marche, sans traverser l'adversaire et sans sortir de l'arène.</summary>
        private void Walk(Fighter f, float direction, float distance)
        {
            if (distance <= 0f || direction == 0f) return;
            Fighter other = f.Side == Side.Hero ? Boss : Hero;
            float newX = ClampX(f.X + direction * distance, f.HalfWidth);

            float minDistance = f.HalfWidth + other.HalfWidth + 0.05f;
            bool toward = Math.Sign(other.X - f.X) == Math.Sign(direction);
            if (toward && !other.IsDead)
            {
                float limit = other.X - Math.Sign(other.X - f.X) * minDistance;
                if (Math.Abs(other.X - newX) < minDistance) newX = Math.Abs(other.X - f.X) < minDistance ? f.X : limit;
            }
            f.X = newX;
        }

        private float ClampX(float x, float halfWidth) =>
            Math.Max(Settings.arena.minX + halfWidth, Math.Min(Settings.arena.maxX - halfWidth, x));

        private static (float, float) Body(Fighter f) => (f.Left, f.Right);

        /// <summary>La zone touchée par un coup : depuis le bord avant du corps, sur "range" vers l'avant.</summary>
        private static (float, float) FrontReach(Fighter f, float range)
        {
            float front = f.X + f.Facing * f.HalfWidth * 0.5f;
            float end = f.X + f.Facing * (f.HalfWidth + range);
            return (Math.Min(front, end), Math.Max(front, end));
        }

        private static bool Overlaps((float min, float max) a, (float min, float max) b) => a.min < b.max && b.min < a.max;
    }
}
