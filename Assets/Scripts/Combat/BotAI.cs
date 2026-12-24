using UnityEngine;

/// <summary>
/// Medium-strength bot: human-like reaction delays, sensible punch choice by
/// range, blocks sometimes, manages stamina, occasional combos and mistakes.
/// Difficulty is intentionally "средний": beatable, but will punish whiffs.
/// </summary>
public class BotAI
{
    private readonly FighterBrain _self;
    private float _thinkTimer;
    private float _reactTimer;
    private int _planPunch = -1;
    private float _planMove;
    private float _planBlockT;
    private float _comboWindow;
    private PunchDef _lastThrow;
    private bool _downWillStand = true;
    private bool _subscribed;

    public BotAI(FighterBrain self)
    {
        _self = self;
    }

    public void Subscribe()
    {
        if (_subscribed) return;
        _subscribed = true;
        _self.DownStarted += OnSelfDown;
    }

    public void Unsubscribe()
    {
        if (!_subscribed || _self == null) return;
        _subscribed = false;
        _self.DownStarted -= OnSelfDown;
    }

    private void OnSelfDown(FighterBrain b)
    {
        // decide at the bell of the fall whether the bot can rally
        float chance = 0.92f - b.LastHitSeverity * 0.55f - Mathf.Max(0, b.Downs - 1) * 0.12f;
        _downWillStand = b.Hp > 0f && Random.value < Mathf.Clamp01(chance);
        _self.HoldingGetup = false;
    }

    public void NotifyOpponentDown()
    {
        ResetPlan();
        _self.MoveInput = 0f;
        _self.WantBlock = false;
        _self.HoldingGetup = false;
    }

    private void ResetPlan()
    {
        _planPunch = -1;
        _planMove = 0f;
        _planBlockT = 0f;
        _comboWindow = 0f;
    }

    public void Tick(float dt)
    {
        if (_self == null || _self.Char == null) return;
        var opp = _self.Opponent;
        if (opp == null) return;

        // ---- down: get up if decided, battled in by the referee count ----
        if (_self.IsDown)
        {
            _self.HoldingGetup = _downWillStand && _self.DownTime > 1.1f;
            _self.MoveInput = 0f;
            _self.WantBlock = false;
            return;
        }
        if (!_self.ControlEnabled) return;
        if (_self.State == FighterState.Celebrating) return;

        float dist = Mathf.Abs(opp.PlanPosition.x - _self.PlanPosition.x);
        float toward = Mathf.Sign(opp.PlanPosition.x - _self.PlanPosition.x);
        float myStam = _self.StaminaFrac;
        float oppStam = opp.StaminaFrac;
        bool oppAttacking = opp.State == FighterState.Punching;
        bool oppTired = oppStam < 0.3f;
        bool iAmBusy = _self.State == FighterState.Punching || _self.State == FighterState.Stun || _self.State == FighterState.GettingUp || _self.State == FighterState.Wobbling;

        // ---- reaction to incoming punch (medium reflexes) ----
        _reactTimer -= dt;
        if (oppAttacking && !iAmBusy && _self.State != FighterState.Blocking)
        {
            if (_reactTimer <= 0f)
            {
                float blockChance = 0.34f + (oppStam < 0.2f ? -0.1f : 0.05f) + (_self.HpFrac < 0.4f ? 0.1f : 0f);
                if (Random.value < blockChance)
                {
                    _planBlockT = Random.Range(0.35f, 0.7f);
                    _reactTimer = Random.Range(0.4f, 0.8f);
                }
                else if (dist > 1.1f)
                {
                    _planMove = -toward; // step out of range sometimes
                    _planBlockT = 0.3f;
                    _reactTimer = Random.Range(0.5f, 0.9f);
                }
                else
                {
                    _reactTimer = Random.Range(0.18f, 0.4f);
                }
            }
        }
        _planBlockT = Mathf.Max(0f, _planBlockT - dt);
        _self.WantBlock = _planBlockT > 0f && !iAmBusy;

        // ---- combo follow-up after landing a clean hit ----
        _comboWindow = Mathf.Max(0f, _comboWindow - dt);
        if (_comboWindow > 0f && _self.State == FighterState.Free && !opp.IsDown && dist < 1.5f)
        {
            int idx = _lastThrow != null && _lastThrow.KeyIndex == 0 ? 3 : Random.Range(0, 6);
            if (_self.TryPunch(idx)) { _comboWindow = 0f; _lastThrow = PunchTable.ByKeyIndex(idx); }
        }

        // ---- think at human pace ----
        _thinkTimer -= dt;
        if (_thinkTimer <= 0f)
        {
            _thinkTimer = Random.Range(0.16f, 0.3f);
            Plan(dist, toward, myStam, oppTired, iAmBusy);
        }

        // ---- execute movement plan ----
        if (!iAmBusy && _self.State != FighterState.Blocking)
        {
            if (_planBlockT > 0f)
            {
                _self.MoveInput = 0f;
            }
            else
            {
                float desired = _planMove;
                // keep preferred range
                if (dist > 1.35f) desired = toward;
                else if (dist < 0.75f && _planMove == 0f) desired = -toward * 0.4f;
                _self.MoveInput = desired;
            }
        }
        else if (_self.State == FighterState.Blocking)
        {
            _self.MoveInput = _planMove * 0.5f;
        }
        else
        {
            _self.MoveInput = 0f;
        }

        // ---- execute punch plan ----
        if (_planPunch >= 0 && !iAmBusy && dist < _planRange + 0.25f && !opp.IsDown)
        {
            int p = _planPunch;
            _planPunch = -1;
            if (_self.TryPunch(p))
            {
                _lastThrow = PunchTable.ByKeyIndex(p);
                if (Random.value < 0.38f) _comboWindow = 0.8f;
            }
        }
        else if (_planPunch >= 0 && dist >= _planRange + 0.25f)
        {
            _planPunch = -1; // out of reach now, re-plan next think
        }
    }

    private float _planRange;

    private void Plan(float dist, float toward, float myStam, bool oppTired, bool iAmBusy)
    {
        if (iAmBusy) { _planPunch = -1; return; }
        if (OpponentIsDown()) { _planPunch = -1; _planMove = 0f; return; }

        float aggression = _self.HpFrac < 0.35f ? 0.4f : 0.62f;
        if (myStam < 0.22f) aggression *= 0.55f; // exhausted bot gets cautious
        if (oppTired) aggression += 0.18f;

        // movement intent
        _planMove = 0f;
        if (dist > 1.3f) _planMove = toward;
        else if (dist < 0.7f && Random.value < 0.35f) _planMove = -toward; // give ground
        else if (Random.value < 0.3f) _planMove = toward * Random.Range(-1f, 1f);

        // low stamina: breathe instead of trading
        if (myStam < 0.18f)
        {
            _planMove = -toward;
            _planPunch = -1;
            return;
        }

        if (Random.value > aggression) { _planPunch = -1; return; }

        // choose by range
        int pick;
        if (dist > 1.25f)
        {
            pick = Random.value < 0.55f ? 0 : 3; // jab / cross at range
            _planRange = 1.42f;
        }
        else if (dist > 0.95f)
        {
            float r = Random.value;
            pick = r < 0.3f ? 0 : r < 0.62f ? 3 : r < 0.83f ? 1 : 4;
            _planRange = 1.3f;
        }
        else
        {
            float r = Random.value;
            if ((oppTired || _self.HpFrac > 0.7f) && r < 0.3f) pick = _self.StaminaFrac > 0.5f ? 5 : 2;
            else if (r < 0.55f) pick = Random.value < 0.5f ? 1 : 4;
            else pick = Random.value < 0.5f ? 0 : 3;
            _planRange = 1.05f;
        }
        // stamina cost awareness: save uppercuts unless fresh
        var pd = PunchTable.ByKeyIndex(pick);
        if (pd.StaminaCost > _self.Stamina * 0.9f) pick = pd.LeftArm ? 0 : 3;
        // bot sometimes hangs back after affecting damage taken (hurt) — handled by aggression
        _planPunch = pick;
    }

    private bool OpponentIsDown()
    {
        return _self.Opponent != null && _self.Opponent.IsDown;
    }

    /// Called by FightManager when the bot lands a clean shot (for combo logic).
    public void OnLandedClean()
    {
        _comboWindow = 0.75f;
    }
}
