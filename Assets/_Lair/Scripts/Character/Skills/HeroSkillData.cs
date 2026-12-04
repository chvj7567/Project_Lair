using System;
using Lair.Data;

namespace Lair.Character
{
    //# 영웅 스킬 데이터의 추상 베이스. HeroSkill.json·HeroSkill_Param.json 조립 결과로 만든다(so-to-json-migration §7.3).
    //# 서브클래스가 수치 + behavior 를 캡슐화한다. 공유 인스턴스이므로 가변 상태는 보관 금지 — CreateRuntime() 이 만든 런타임이 보유.
    public abstract class HeroSkillData
    {
        protected HeroSkillData(string displayName)
        {
            DisplayName = displayName;
        }

        public string DisplayName { get; }

        //# 같은 프레임에 여러 스킬 조건이 참일 때 먼저 Tick 되는 순서 — 클수록 먼저. 기본 0(기존 스킬은 활성화 순서 유지).
        public virtual int CastPriority => 0;

        //# 활성화 시 1회 호출. 이 스킬의 가변 상태 런타임 생성.
        public abstract IHeroSkillRuntime CreateRuntime();

        //# EHeroSkill → 런타임. 새 스킬은 여기 한 줄 + 런타임 클래스. 우선순위는 해금 순서(3번 스킬이 이동 기회를 먼저 갖는다).
        public static HeroSkillData Create(HeroSkillEntry entry)
        {
            switch (entry.Id)
            {
                case EHeroSkill.BellSmash: return new CombatSkillData(entry, p => new BellSmashRuntime(p), 0);
                case EHeroSkill.EarRinging: return new CombatSkillData(entry, p => new EarRingingRuntime(p), 1);
                case EHeroSkill.GreatToll: return new CombatSkillData(entry, p => new GreatTollRuntime(p), 2);
                case EHeroSkill.LanternEmber: return new CombatSkillData(entry, p => new LanternEmberRuntime(p), 0);
                case EHeroSkill.LanternTrail: return new CombatSkillData(entry, p => new LanternTrailRuntime(p), 1);
                case EHeroSkill.LanternIgnition: return new CombatSkillData(entry, p => new DetonateZonesRuntime(p, EVisual.SkillLanternIgnitionFx), 2);
                case EHeroSkill.NeedleThrow: return new CombatSkillData(entry, p => new NeedleThrowRuntime(p), 0);
                case EHeroSkill.ThreadRide: return new CombatSkillData(entry, p => new ThreadRideRuntime(p), 1);
                case EHeroSkill.KnotPull: return new CombatSkillData(entry, p => new KnotPullRuntime(p), 2);
                case EHeroSkill.CoffinSweep: return new CombatSkillData(entry, p => new CoffinSweepRuntime(p), 0);
                case EHeroSkill.CoffinDrop: return new CombatSkillData(entry, p => new CoffinDropRuntime(p), 1);
                case EHeroSkill.CoffinBulwark: return new CombatSkillData(entry, p => new CoffinBulwarkRuntime(p), 2);
                case EHeroSkill.CorrosiveFlask: return new CombatSkillData(entry, p => new CorrosiveFlaskRuntime(p), 0);
                case EHeroSkill.CoagulantFlask: return new CombatSkillData(entry, p => new CoagulantFlaskRuntime(p), 1);
                case EHeroSkill.ChainReaction: return new CombatSkillData(entry, p => new DetonateZonesRuntime(p, EVisual.SkillChainReactionFx), 2);
                case EHeroSkill.ShieldCharge: return new CombatSkillData(entry, p => new ShieldChargeRuntime(p), 0);
                case EHeroSkill.ShieldStance: return new CombatSkillData(entry, p => new ShieldStanceRuntime(p), 1);
                case EHeroSkill.Riposte: return new CombatSkillData(entry, p => new RiposteRuntime(p), 2);
                case EHeroSkill.PiercingLine: return new CombatSkillData(entry, p => new PiercingLineRuntime(p), 0);
                case EHeroSkill.StepBackShot: return new CombatSkillData(entry, p => new StepBackShotRuntime(p), 1);
                case EHeroSkill.ThousandPace: return new CombatSkillData(entry, p => new ThousandPaceRuntime(p), 2);
                case EHeroSkill.ShadowCut: return new CombatSkillData(entry, p => new ShadowCutRuntime(p), 0);
                case EHeroSkill.KnifeScatter: return new CombatSkillData(entry, p => new KnifeScatterRuntime(p), 1);
                case EHeroSkill.FinishingStrike: return new CombatSkillData(entry, p => new FinishingStrikeRuntime(p), 2);
                case EHeroSkill.RopeHook: return new CombatSkillData(entry, p => new RopeHookRuntime(p), 0);
                case EHeroSkill.Throw: return new CombatSkillData(entry, p => new ThrowRuntime(p), 1);
                case EHeroSkill.Whirlwind: return new CombatSkillData(entry, p => new WhirlwindRuntime(p), 2);
                case EHeroSkill.StaffWave: return new CombatSkillData(entry, p => new StaffWaveRuntime(p), 0);
                case EHeroSkill.SealTalisman: return new CombatSkillData(entry, p => new SealTalismanRuntime(p), 1);
                case EHeroSkill.GreatRite: return new CombatSkillData(entry, p => new GreatRiteRuntime(p), 2);
                default: throw new ArgumentOutOfRangeException(nameof(entry), entry.Id, "HeroSkillData.Create 에 없는 스킬");
            }
        }
    }

    //# JSON 수치 묶음 + 런타임 생성기.
    public sealed class CombatSkillData : HeroSkillData
    {
        private readonly Func<HeroSkillParams, IHeroSkillRuntime> _factory;
        private readonly int _priority;

        public CombatSkillData(HeroSkillEntry entry, Func<HeroSkillParams, IHeroSkillRuntime> factory, int priority) : base(entry.DisplayName)
        {
            Id = entry.Id;
            Params = entry.Params;
            _factory = factory;
            _priority = priority;
        }

        public EHeroSkill Id { get; }
        public HeroSkillParams Params { get; }
        public override int CastPriority => _priority;
        public override IHeroSkillRuntime CreateRuntime() => _factory(Params);
    }

    //# 영웅 HP 구간 하나가 여는 스킬 — HeroSkillRunner.Bind 입력 (HeroArchetype_Skill 한 행을 스킬 인스턴스로 푼 것).
    public readonly struct HeroSkillPhase
    {
        public readonly float HpFraction;
        public readonly HeroSkillData Skill;

        public HeroSkillPhase(float hpFraction, HeroSkillData skill)
        {
            HpFraction = hpFraction;
            Skill = skill;
        }
    }
}
