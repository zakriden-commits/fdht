using System.Collections.Generic;

/// <summary>Playable fighter definitions: stats drive combat feel.</summary>
public class FighterData
{
    public string Id;
    public string DisplayName;
    public string Description;
    public float HpMax;
    public float StaminaMax;     // spent on punches, regens over time
    public float Speed;          // footwork + punch speed multiplier
    public float Power;          // damage multiplier
    public float Chin;           // knockdown resistance multiplier
    public float StaminaRegen;   // per second
    public float ReachMul;       // arm length flavour

    public static readonly Dictionary<string, FighterData> All = new Dictionary<string, FighterData>
    {
        { "belya", new FighterData {
            Id = "belya", DisplayName = "Беля",
            Description = "Худоватый, быстрый. Чёрные волосы с белым круглым локоном, небольшая бородка.",
            HpMax = 92f, StaminaMax = 115f, Speed = 1.18f, Power = 0.92f, Chin = 0.92f, StaminaRegen = 13f, ReachMul = 1.0f } },
        { "shram", new FighterData {
            Id = "shram", DisplayName = "Шрам",
            Description = "Низкий и невероятно накаченный. Жёлтые волосы и фирменный шрам через щеку.",
            HpMax = 118f, StaminaMax = 100f, Speed = 0.9f, Power = 1.18f, Chin = 1.22f, StaminaRegen = 9.5f, ReachMul = 0.97f } },
        { "seriy", new FighterData {
            Id = "seriy", DisplayName = "Серый",
            Description = "Аккуратный, обычный. Не качок и не худой. Серые волосы, спокойный характер.",
            HpMax = 102f, StaminaMax = 105f, Speed = 1.03f, Power = 1.02f, Chin = 1.05f, StaminaRegen = 11f, ReachMul = 1.02f } },
    };

    public static bool IsFighter(string id) => All.ContainsKey(id);
}

/// <summary>Punch table: keys 1-6 (left straight/hook/upper, right straight/hook/upper).</summary>
public class PunchDef
{
    public string Id;        // jabL, hookL, upperL, crossR, hookR, upperR
    public string Clip;
    public bool LeftArm;
    public bool IsUpper;
    public bool IsHook;
    public float Damage;
    public float StaminaCost;
    public float Duration;   // seconds at speed 1
    public float HitTime;    // normalized clip time of contact
    public float Range;      // max center distance for hit
    public float KnockFactor; // knockdown balance multiplier
    public float StunTime;
    public int KeyIndex;     // 0..5 for keys 1..6
}

public static class PunchTable
{
    public static readonly PunchDef[] All =
    {
        new PunchDef { Id="jabL",   Clip="jabL",   LeftArm=true,  Damage=5f,  StaminaCost=4f,  Duration=0.36f, HitTime=0.48f, Range=1.42f, KnockFactor=0.55f, StunTime=0.16f, KeyIndex=0 },
        new PunchDef { Id="hookL",  Clip="hookL",  LeftArm=true,  IsHook=true, Damage=9.5f, StaminaCost=7f, Duration=0.50f, HitTime=0.52f, Range=1.18f, KnockFactor=1.0f, StunTime=0.32f, KeyIndex=1 },
        new PunchDef { Id="upperL", Clip="upperL", LeftArm=true,  IsUpper=true, Damage=13f, StaminaCost=10f, Duration=0.58f, HitTime=0.56f, Range=1.06f, KnockFactor=1.35f, StunTime=0.5f, KeyIndex=2 },
        new PunchDef { Id="crossR", Clip="crossR", LeftArm=false, Damage=7.5f, StaminaCost=6f, Duration=0.45f, HitTime=0.50f, Range=1.46f, KnockFactor=0.8f, StunTime=0.24f, KeyIndex=3 },
        new PunchDef { Id="hookR",  Clip="hookR",  LeftArm=false, IsHook=true, Damage=10.5f, StaminaCost=8f, Duration=0.52f, HitTime=0.52f, Range=1.20f, KnockFactor=1.1f, StunTime=0.36f, KeyIndex=4 },
        new PunchDef { Id="upperR", Clip="upperR", LeftArm=false, IsUpper=true, Damage=14f, StaminaCost=11f, Duration=0.60f, HitTime=0.56f, Range=1.08f, KnockFactor=1.45f, StunTime=0.55f, KeyIndex=5 },
    };

    public static PunchDef ByKeyIndex(int i) => All[i];
    public static PunchDef ById(string id)
    {
        foreach (var p in All) if (p.Id == id) return p;
        return All[0];
    }
}
