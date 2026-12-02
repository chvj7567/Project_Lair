using Lair.Character;
using Lair.Data;
using UnityEngine;

namespace Lair.RunMode
{
    public static class RunMonsterBasicTraits
    {
        private const float WispPowerPerAlly = 0.05f;
        private const float WraithDefenseRadius = 3f;
        private const float WraithDamageMultiplier = 0.85f;
        private const float ReaperCooldownPerHit = 0.05f;
        private const int ReaperMaxStreak = 3;
        private const float ReaperStreakTimeout = 2f;
        private const float HexMaxBonus = 0.2f;
        private const float PhantomMaxSpeedBonus = 0.25f;
        private const float PhantomFullBoostDistance = 5f;

        public static void ConfigureHero(MeleeAttacker attacker)
        {
            attacker?.ConfigureBasicDamage(ProtectNearWraith);
        }

        public static void ConfigureMonster(EMonster species, int basePower, MeleeAttacker attacker, SimpleMover mover)
        {
            switch (species)
            {
                case EMonster.Wisp when attacker != null:
                    Transform self = attacker.transform;
                    attacker.ConfigureBasicDamage((target, distance, damage) =>
                        damage + basePower * WispPowerPerAlly * CountOtherWisps(self));
                    break;
                case EMonster.Reaper when attacker != null:
                    ReaperStreak streak = new ReaperStreak();
                    attacker.ConfigureBasicHitStreak(streak.CooldownMultiplierAt, streak.RecordHit);
                    break;
                case EMonster.Hex when attacker != null:
                    attacker.ConfigureBasicDamage((target, distance, damage) =>
                        damage + basePower * HexMaxBonus * Mathf.Clamp01(distance / Mathf.Max(0.001f, attacker.Range)));
                    break;
                case EMonster.Phantom when mover != null:
                    mover.ConfigurePursuitSpeed(PursuitSpeedMultiplier);
                    break;
            }
        }

        public static float PursuitSpeedMultiplier(float distance, float attackRange)
        {
            float progress = Mathf.Clamp01((distance - attackRange) / PhantomFullBoostDistance);
            return 1f + PhantomMaxSpeedBonus * progress;
        }

        private static int CountOtherWisps(Transform self)
        {
            int count = 0;
            foreach (CharacterRegistry.Entry entry in CharacterRegistry.Monsters)
            {
                if (entry.Transform != self && IsAliveSpecies(entry, EMonster.Wisp))
                {
                    count++;
                }
            }
            return count;
        }

        private static float ProtectNearWraith(IHealth target, float distance, float damage)
        {
            if (target is not Component targetComponent || targetComponent == null)
                return damage;

            Vector3 position = targetComponent.transform.position;
            float radiusSquared = WraithDefenseRadius * WraithDefenseRadius;
            foreach (CharacterRegistry.Entry entry in CharacterRegistry.Monsters)
            {
                if (IsAliveSpecies(entry, EMonster.Wraith) &&
                    (entry.Transform.position - position).sqrMagnitude <= radiusSquared)
                {
                    return damage * WraithDamageMultiplier;
                }
            }
            return damage;
        }

        private static bool IsAliveSpecies(CharacterRegistry.Entry entry, EMonster species)
        {
            return entry.Transform != null && entry.Health != null && entry.Health.IsAlive &&
                entry.Tag != null && MonsterGrades.BaseOf(entry.Tag.Key) == species;
        }

        private sealed class ReaperStreak
        {
            private int _hits;
            private float _lastHitTime = float.NegativeInfinity;

            public float CooldownMultiplierAt(float now)
            {
                return now - _lastHitTime < ReaperStreakTimeout ? 1f - _hits * ReaperCooldownPerHit : 1f;
            }

            public void RecordHit(float now)
            {
                if (now - _lastHitTime >= ReaperStreakTimeout)
                {
                    _hits = 0;
                }
                _hits = Mathf.Min(_hits + 1, ReaperMaxStreak);
                _lastHitTime = now;
            }
        }
    }
}
