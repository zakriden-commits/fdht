using System;
using UnityEngine;

public enum FighterState
{
    Free, Punching, Blocking, Stun, KnockdownFall, Down, GettingUp, Wobbling, KoDown, Celebrating, StoryIdle
}

/// <summary>
/// One fighter brain (human or bot). Handles movement, punches on keys 1-6,
/// blocking, damage, knockdown balance, ragdoll falls, get-ups (hold SPACE),
/// stamina/breathing and facial expressions.
/// </summary>
public class FighterBrain : MonoBehaviour
{
    public CharacterInstance Char;
    public FighterData Data;
    public bool IsPlayer;
    public FighterBrain Opponent;

    public FighterState State { get; private set; } = FighterState.Free;
    public float Hp;
    public float Stamina;
    public float Balance;          // knockdown meter 0..100
    public int Downs;
    public float ScoreDamage;
    public float Facing = 1f;      // +1 toward +X, -1 toward -X
    public bool ControlEnabled;
    public bool InputHuman;

    // inputs (set by keyboard or BotAI)
    public float MoveInput;
    public bool WantBlock;
    public bool HoldingGetup;

    // knockdown info
    public float LastHitSeverity;
    public float GetupProgress;
    public float DownTime { get; private set; }

    public event Action<FighterBrain> DownStarted;
    public event Action<FighterBrain> StoodUp;
    public event Action<FighterBrain, PunchDef, float, bool> HitLanded; // self=attacker

    private PunchDef _punch;
    private float _punchT;
    private float _punchDur;
    private bool _hitChecked;
    private float _stateT;
    private float _stunDur;
    private float _lastHitAgo = 99f;
    private float _pushVel;
    private float _lungeVel;
    private float _gaspTimer = 3f;
    private bool _gettingUpStarted;
    private bool _wasBlockingPose;
    private Vector3 _fightPos;
    private float _yaw;

    public float HpFrac => Data != null ? Mathf.Clamp01(Hp / Data.HpMax) : 1f;
    public float StaminaFrac => Data != null ? Mathf.Clamp01(Stamina / Data.StaminaMax) : 1f;
    public bool IsDown => State == FighterState.Down || State == FighterState.KnockdownFall || State == FighterState.KoDown;
    public bool CanBeHit => State != FighterState.Down && State != FighterState.KnockdownFall &&
                            State != FighterState.KoDown && State != FighterState.Celebrating && State != FighterState.StoryIdle;

    public void Init(CharacterInstance ch, FighterData data, bool isPlayer, bool human)
    {
        Char = ch;
        Data = data;
        IsPlayer = isPlayer;
        InputHuman = human;
        Hp = data.HpMax;
        Stamina = data.StaminaMax;
        _fightPos = ch.transform.position;
        _yaw = ch.transform.eulerAngles.y;
        Char.Pose.Play("idle", 0.1f);
    }

    public void SetOpponent(FighterBrain o) { Opponent = o; }

    public void ResetForFight(Vector3 pos, float yawDeg)
    {
        Hp = Data.HpMax; Stamina = Data.StaminaMax; Balance = 0f; Downs = 0;
        ScoreDamage = 0f; GetupProgress = 0f; LastHitSeverity = 0f; DownTime = 0f;
        State = FighterState.Free;
        _pushVel = 0f; _lungeVel = 0f; _punch = null; _hitChecked = false; _gettingUpStarted = false;
        if (Char.Ragdoll.Active) Char.Ragdoll.Disable();
        Char.Pose.Enabled = true;
        Char.SetExpression("base");
        _fightPos = pos;
        _yaw = yawDeg;
        Char.transform.position = pos;
        Char.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
        Char.Pose.Play("idle", 0.1f);
        Facing = pos.x <= 0f ? 1f : -1f;
    }

    // ------------------------------------------------------------- input ---
    private void ReadHumanInput()
    {
        MoveInput = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) MoveInput = -1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) MoveInput = 1f;
        WantBlock = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        HoldingGetup = Input.GetKey(KeyCode.Space);
        if (!ControlEnabled || IsDown) return;
        if (State == FighterState.Free || State == FighterState.Blocking)
        {
            for (int i = 0; i < 6; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                {
                    TryPunch(i);
                    break;
                }
            }
        }
    }

    // ------------------------------------------------------------ punches --
    public bool TryPunch(int keyIndex)
    {
        if (State != FighterState.Free && State != FighterState.Blocking) return false;
        if (Opponent == null || Opponent.IsDown) return false;
        PunchDef def = PunchTable.ByKeyIndex(keyIndex);
        float sf = StaminaFrac;
        float cost = def.StaminaCost;
        if (Stamina < 2f) return false;
        Stamina = Mathf.Max(0f, Stamina - cost);
        float tiredSlow = sf < 0.25f ? 0.76f : 1f;
        _punch = def;
        _punchT = 0f;
        _punchDur = def.Duration / (Data.Speed * tiredSlow);
        _hitChecked = false;
        State = FighterState.Punching;
        _stateT = 0f;
        _lungeVel = Facing * (def.IsUpper ? 0.5f : 0.9f);
        Char.Pose.Play(def.Clip, 0.06f, 1f / Mathf.Max(0.05f, _punchDur));
        Ctx.Audio.PlaySwing(def.IsUpper || def.IsHook ? 1f : 0.5f);
        if (sf < 0.3f && UnityEngine.Random.value < 0.5f) Ctx.Audio.PlayGasp(true);
        return true;
    }

    private void ResolveContact()
    {
        _hitChecked = true;
        if (_punch == null || Opponent == null || !Opponent.CanBeHit) return;
        float dist = Mathf.Abs(Opponent._fightPos.x - _fightPos.x);
        float range = _punch.Range * Data.ReachMul + 0.06f;
        bool facingOk = Mathf.Sign(Opponent._fightPos.x - _fightPos.x) == Facing || dist < 0.3f;
        if (dist > range || !facingOk) return;

        bool blocked = Opponent.State == FighterState.Blocking && Opponent.Stamina > 1f;
        float sf = StaminaFrac;
        float dmg = _punch.Damage * Data.Power * (0.82f + 0.18f * sf) * UnityEngine.Random.Range(0.92f, 1.08f);
        if (sf < 0.25f) dmg *= 0.75f;
        if (blocked) dmg *= 0.16f;
        // body shots to a tired opponent hit harder
        Opponent.TakeHit(this, _punch, dmg, blocked);
        HitLanded?.Invoke(this, _punch, dmg, blocked);
    }

    public void TakeHit(FighterBrain attacker, PunchDef def, float dmg, bool blocked)
    {
        if (!CanBeHit || IsDown) return;
        Hp = Mathf.Max(0f, Hp - dmg);
        ScoreDamage += dmg;
        _lastHitAgo = 0f;
        if (!blocked)
        {
            Balance += dmg * def.KnockFactor * 4.4f * (100f / Data.Chin) * (def.IsUpper ? 1.2f : 1f);
        }
        else
        {
            Balance += dmg * 2f;
        }

        bool headShot = def.IsUpper || def.IsHook || UnityEngine.Random.value < 0.68f;
        // audio + camera
        string kind = blocked ? "block" : (def.IsUpper || dmg > 11f) ? "power" : (headShot ? "head" : "body");
        Ctx.Audio.PlayHit(kind, Mathf.Clamp01(dmg / 14f));
        if (blocked || def.Clip.StartsWith("jab")) Ctx.Audio.PlayOneShot(UnityEngine.Random.value < 0.5f ? "hit_body_1" : "hit_body_2", 0.25f);
        if (UnityEngine.Random.value < 0.55f) Ctx.Audio.PlayGrunt();
        Ctx.Cam.AddShake(blocked ? 0.10f : def.IsUpper ? 0.42f : def.IsHook ? 0.3f : 0.16f);
        if (def.IsUpper && !blocked) Ctx.Cam.Hitstop(0.055f);
        else if (def.IsHook && !blocked) Ctx.Cam.Hitstop(0.03f);

        float push = blocked ? 1.1f : 1.4f + dmg * 0.14f + (def.IsUpper ? 1.2f : 0f);
        _pushVel = attacker.Facing * push;

        if (HpFrac < 0.5f) Char.SetExpression("hurt");

        bool knockdownNow = !blocked && (Balance >= 100f || Hp <= 0f || (HpFrac < 0.16f && def.IsUpper && Balance > 78f));
        if (knockdownNow)
        {
            StartKnockdown(attacker, def, dmg);
            return;
        }
        if (State == FighterState.Punching && (def.IsUpper || UnityEngine.Random.value < 0.5f))
        {
            // interrupted mid-punch gets stuffed
            _punch = null;
        }
        if (blocked)
        {
            // small reaction, stay in block
            Char.Pose.Play("block", 0.05f);
            _wasBlockingPose = true;
            return;
        }
        State = FighterState.Stun;
        _stunDur = def.StunTime * (headShot ? 1f : 0.9f);
        _stateT = 0f;
        Char.Pose.Play(headShot ? "hitHead" : "hitBody", 0.05f);
    }

    private void StartKnockdown(FighterBrain attacker, PunchDef def, float dmg)
    {
        Downs++;
        LastHitSeverity = Mathf.Clamp01(0.3f + dmg / 42f + def.KnockFactor * 0.18f + (Hp <= 0f ? 0.45f : 0f));
        Char.SetExpression("hurt");
        State = FighterState.KnockdownFall;
        _stateT = 0f;
        GetupProgress = 0f;
        DownTime = 0f;
        _gettingUpStarted = false;
        // stiffen into a reaction pose, then physics takes over
        Char.Pose.Play("hitHead", 0.04f, 1.6f);
        Vector3 dir = new Vector3(attacker.Facing, 0.15f, 0.15f).normalized;
        _fallDir = dir;
        _fallPower = 2.1f + dmg * 0.08f + (def.IsUpper ? 0.7f : 0f);
        Ctx.Audio.PlayOneShot("knockdown", 0.9f);
        Ctx.Audio.PlayCrowdGasp();
        DownStarted?.Invoke(this);
    }

    private Vector3 _fallDir = Vector3.back;
    private float _fallPower = 2.4f;

    /// Seconds needed (holding) to complete get-up progress 0..1.
    public float GetupRate()
    {
        if (Hp <= 0f) return 0f;
        float r = 0.30f * (0.3f + 0.7f * HpFrac) * (1f - LastHitSeverity * 0.52f) * (1f - Mathf.Max(0, Downs - 1) * 0.16f);
        return Mathf.Clamp(r, 0.02f, 0.5f);
    }

    public void BeginGetUp()
    {
        if (State != FighterState.Down || _gettingUpStarted) return;
        _gettingUpStarted = true;
        State = FighterState.GettingUp;
        _stateT = 0f;
        if (Char.Ragdoll.Active) Char.Ragdoll.Disable();
        Char.Pose.Enabled = true;
        Char.SetExpression(LastHitSeverity > 0.62f ? "angry" : (HpFrac < 0.45f ? "hurt" : "base"));
        // keep the fallen heading (body may have yawed during fall) — align to opponent
        _fightPos = Char.transform.position;
        _fightPos.y = ArenaBuilder.PlatformTopY;
        Char.Pose.Play("getup", 0.10f, 1.15f);
        StoodUp?.Invoke(this);
    }

    public void SetCelebrate()
    {
        State = FighterState.Celebrating;
        if (Char.Ragdoll.Active) Char.Ragdoll.Disable();
        Char.Pose.Enabled = true;
        Char.SetExpression(IsPlayer ? "smile" : "base");
        Char.Pose.Play("celebrate", 0.25f);
    }

    public void SetLose()
    {
        State = FighterState.Celebrating;
        if (Char.Ragdoll.Active) Char.Ragdoll.Disable();
        Char.Pose.Enabled = true;
        Char.SetExpression("hurt");
        Char.Pose.Play("lose", 0.3f);
    }

    public void ForceKoDown()
    {
        State = FighterState.KoDown;
        HoldingGetup = false;
    }

    // -------------------------------------------------------------- story --
    /// External (story) control: brain stops autonomous updates.
    public void EnterStoryMode()
    {
        State = FighterState.StoryIdle;
        ControlEnabled = false;
    }

    public void ExitStoryMode(Vector3 pos, float yawDeg)
    {
        if (Char.Ragdoll.Active) Char.Ragdoll.Disable();
        Char.Pose.Enabled = true;
        _fightPos = pos;
        _yaw = yawDeg;
        Char.transform.position = pos;
        Char.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
        Facing = yawDeg > 0f ? 1f : -1f;
        State = FighterState.Free;
    }

    public void ScriptedFall(Vector3 dir, float power)
    {
        Char.Pose.Play("hitHead", 0.04f, 1.7f);
        _fallDir = dir; _fallPower = power;
        _stateT = 0f;
        State = FighterState.KnockdownFall;
    }

    public void ScriptedStandAngry()
    {
        if (Char.Ragdoll.Active) Char.Ragdoll.Disable();
        Char.Pose.Enabled = true;
        Char.SetExpression("angry");
        Char.Pose.Play("getup", 0.12f, 1.5f);
        State = FighterState.GettingUp;
        _stateT = 0f;
    }

    // ------------------------------------------------------------- update --
    private void Update()
    {
        if (Char == null || Data == null) return;
        if (State == FighterState.StoryIdle) return;

        if (InputHuman && ControlEnabled) ReadHumanInput();

        _lastHitAgo += Time.deltaTime;
        if (_lastHitAgo > 1.3f) Balance = Mathf.Max(0f, Balance - 15f * Time.deltaTime);

        // stamina regen (not while punching or down)
        if (State == FighterState.Free || State == FighterState.Blocking || State == FighterState.Wobbling || State == FighterState.Stun)
        {
            float rate = Data.StaminaRegen * (State == FighterState.Blocking ? 0.35f : 1f);
            Stamina = Mathf.Min(Data.StaminaMax, Stamina + rate * Time.deltaTime);
        }

        // breathing character from tiredness
        float tired = 1f - StaminaFrac;
        Char.Pose.BreathAmp = 0.2f + tired * 1.15f;
        Char.Pose.BreathRate = 0.85f + tired * 1.5f;
        if (ControlEnabled && tired > 0.62f && State != FighterState.Down)
        {
            _gaspTimer -= Time.deltaTime;
            if (_gaspTimer <= 0f)
            {
                _gaspTimer = UnityEngine.Random.Range(3.5f, 7f);
                Ctx.Audio.PlayGasp(true);
            }
        }

        UpdateFacingAndYaw(Time.deltaTime);

        switch (State)
        {
            case FighterState.Free:
            case FighterState.Blocking:
                UpdateMovement(Time.deltaTime);
                if (WantBlock && ControlEnabled)
                {
                    if (State != FighterState.Blocking)
                    {
                        State = FighterState.Blocking;
                        Char.Pose.Play("block", 0.08f);
                        _wasBlockingPose = true;
                    }
                }
                else if (State == FighterState.Blocking)
                {
                    State = FighterState.Free;
                    PlayMovePose(0.18f);
                }
                break;

            case FighterState.Punching:
                _punchT += Time.deltaTime;
                _stateT += Time.deltaTime;
                _fightPos.x += _lungeVel * Time.deltaTime;
                _lungeVel = Mathf.Lerp(_lungeVel, 0f, 1f - Mathf.Exp(-Time.deltaTime * 5f));
                if (!_hitChecked && _punch != null && _punchT >= _punchDur * _punch.HitTime) ResolveContact();
                if (_punchT >= _punchDur)
                {
                    State = FighterState.Free;
                    _punch = null;
                    PlayMovePose(0.14f);
                }
                break;

            case FighterState.Stun:
                _stateT += Time.deltaTime;
                if (_stateT >= _stunDur)
                {
                    State = FighterState.Free;
                    PlayMovePose(0.15f);
                }
                break;

            case FighterState.KnockdownFall:
                _stateT += Time.deltaTime;
                if (_stateT >= 0.11f)
                {
                    if (!Char.Ragdoll.Active) Char.Ragdoll.Enable(_fallDir, _fallPower);
                    State = FighterState.Down;
                    _stateT = 0f;
                }
                break;

            case FighterState.Down:
                DownTime += Time.deltaTime;
                if (HoldingGetup && Hp > 0f)
                {
                    GetupProgress = Mathf.Min(1f, GetupProgress + Time.deltaTime * GetupRate());
                }
                break;

            case FighterState.GettingUp:
                _stateT += Time.deltaTime;
                if (_stateT > 1.55f)
                {
                    State = FighterState.Wobbling;
                    _stateT = 0f;
                    Balance = 30f;
                    Char.SetExpression(HpFrac < 0.45f ? "hurt" : "base");
                    Char.Pose.Play("idle", 0.25f);
                }
                break;

            case FighterState.Wobbling:
                _stateT += Time.deltaTime;
                UpdateMovement(Time.deltaTime * 0.35f);
                if (_stateT > 0.9f)
                {
                    State = FighterState.Free;
                    PlayMovePose(0.2f);
                }
                break;
        }

        // pushback integration (not while down)
        if (!IsDown && Mathf.Abs(_pushVel) > 0.005f)
        {
            _fightPos.x += _pushVel * Time.deltaTime;
            _pushVel = Mathf.Lerp(_pushVel, 0f, 1f - Mathf.Exp(-Time.deltaTime * 6f));
        }

        // body separation
        if (Opponent != null && !IsDown && !Opponent.IsDown && ControlEnabled)
        {
            float dx = _fightPos.x - Opponent._fightPos.x;
            if (Mathf.Abs(dx) < 0.58f && Mathf.Abs(dx) > 0.0001f)
            {
                float push = (0.58f - Mathf.Abs(dx)) * 0.5f * Mathf.Sign(dx);
                _fightPos.x += push;
            }
        }

        _fightPos.x = Mathf.Clamp(_fightPos.x, -2.78f, 2.78f);
        _fightPos.z = Mathf.Clamp(_fightPos.z, -0.45f, 0.45f);
        if (!IsDown)
        {
            Char.transform.position = _fightPos;
        }
        else
        {
            // keep the root where it fell (ragdoll bodies live in world space)
            _fightPos.x = Char.transform.position.x;
            _fightPos.z = Char.transform.position.z;
        }
    }

    private void UpdateFacingAndYaw(float dt)
    {
        if (Opponent != null && !IsDown && ControlEnabled)
        {
            Facing = Opponent._fightPos.x >= _fightPos.x ? 1f : -1f;
        }
        float blade = 27f;
        float targetYaw = Facing > 0f ? 90f - blade : -(90f - blade);
        Quaternion target = Quaternion.Euler(0, targetYaw, 0);
        Char.transform.rotation = Quaternion.Slerp(Char.transform.rotation, target, 1f - Mathf.Exp(-dt * 10f));
    }

    private void UpdateMovement(float dt)
    {
        if (!ControlEnabled) return;
        float sf = StaminaFrac;
        float speed = 1.55f * Data.Speed * (sf < 0.25f ? 0.82f : 1f);
        if (State == FighterState.Blocking) speed *= 0.42f;
        if (Mathf.Abs(MoveInput) > 0.01f)
        {
            _fightPos.x += MoveInput * speed * dt;
            if (Char.Pose.CurrentClipName != "walk" && State == FighterState.Free)
                Char.Pose.Play("walk", 0.12f, Mathf.Abs(MoveInput) * speed * 0.62f);
        }
        else if (State == FighterState.Free && Char.Pose.CurrentClipName == "walk")
        {
            Char.Pose.Play("idle", 0.18f);
        }
    }

    public void PlayMovePose(float fade)
    {
        if (Mathf.Abs(MoveInput) > 0.01f) Char.Pose.Play("walk", fade);
        else if (State == FighterState.Blocking) Char.Pose.Play("block", fade);
        else Char.Pose.Play("idle", fade);
    }

    /// Current fight-plan position (for camera / referee).
    public Vector3 PlanPosition => _fightPos;

    public void SetPlanPosition(Vector3 p)
    {
        _fightPos = p;
        _fightPos.y = ArenaBuilder.PlatformTopY;
        if (!IsDown) Char.transform.position = _fightPos;
    }

    public void SetFacing(float f) { Facing = Mathf.Sign(f); }

    public bool IsMoving => Mathf.Abs(MoveInput) > 0.01f && (State == FighterState.Free || State == FighterState.Blocking);
}
