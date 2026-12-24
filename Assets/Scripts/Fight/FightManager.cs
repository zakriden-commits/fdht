using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Match flow: entrances, rounds (3×1:00 or 5×1:30), knockdown counts to 10
/// with the referee, knockouts, judges' decision and rematch handling.
/// </summary>
public class FightManager : MonoBehaviour
{
    private enum Phase { Idle, Intro, Fighting, Rest, Counting, Ended }

    private Phase _phase = Phase.Idle;
    private CharacterInstance _pChar, _eChar;
    private FighterBrain _player, _enemy;
    private BotAI _bot;
    private Referee _ref;
    private Coroutine _matchRoutine;
    private Coroutine _countRoutine;
    private bool _matchOver;
    private bool _counting;
    private readonly List<FighterBrain> _downed = new List<FighterBrain>();
    private float _hintT;

    public FighterBrain PlayerBrain => _player;
    public FighterBrain EnemyBrain => _enemy;
    public bool MatchActive => _phase != Phase.Idle && _phase != Phase.Ended;

    public void Init(Referee referee)
    {
        _ref = referee;
    }

    public void StartMatch(string playerId, string enemyId, int rounds, float roundSeconds, bool reuseInstances)
    {
        StopAllCoroutinesSafe();
        _matchOver = false;
        _counting = false;
        _downed.Clear();

        if (!reuseInstances || _pChar == null || _pChar.Id != playerId)
        {
            DisposeFighter(ref _pChar);
            _pChar = CharacterInstance.Create(playerId, Ctx.Boot.transform, Vector3.zero, Quaternion.identity);
            Ctx.PoseHost.Register(_pChar.Pose);
            if (_player != null && _player.Char != _pChar) _player = _pChar.gameObject.AddComponent<FighterBrain>();
        }
        if (!reuseInstances || _eChar == null || _eChar.Id != enemyId)
        {
            DisposeFighter(ref _eChar);
            _eChar = CharacterInstance.Create(enemyId, Ctx.Boot.transform, Vector3.zero, Quaternion.identity);
            Ctx.PoseHost.Register(_eChar.Pose);
            if (_enemy != null && _enemy.Char != _eChar) _enemy = _eChar.gameObject.AddComponent<FighterBrain>();
        }
        if (_player == null) _player = _pChar.gameObject.AddComponent<FighterBrain>();
        if (_enemy == null) _enemy = _eChar.gameObject.AddComponent<FighterBrain>();
        _player.Init(_pChar, FighterData.All[playerId], true, true);
        _enemy.Init(_eChar, FighterData.All[enemyId], false, false);
        _player.SetOpponent(_enemy);
        _enemy.SetOpponent(_player);
        if (_bot != null) _bot.Unsubscribe();
        _bot = new BotAI(_enemy);
        _bot.Subscribe();
        _player.DownStarted -= OnBrainDown;
        _enemy.DownStarted -= OnBrainDown;
        _enemy.HitLanded -= OnHitLanded;
        _player.DownStarted += OnBrainDown;
        _enemy.DownStarted += OnBrainDown;
        _enemy.HitLanded += OnHitLanded;

        Ctx.UI.ShowScreen("hud");
        Ctx.UI.ResetGhosts();
        Ctx.UI.HideCount();
        Ctx.UI.SetGetupProgress(-1f);
        _matchRoutine = StartCoroutine(MatchRoutine(rounds, roundSeconds));
    }


    private void StopAllCoroutinesSafe()
    {
        if (_matchRoutine != null) StopCoroutine(_matchRoutine);
        if (_countRoutine != null) StopCoroutine(_countRoutine);
        _matchRoutine = null; _countRoutine = null;
    }

    private void DisposeFighter(ref CharacterInstance ch)
    {
        if (ch == null) return;
        ch.Dispose();
        ch = null;
    }

    public void AbortMatch()
    {
        StopAllCoroutinesSafe();
        _phase = Phase.Idle;
        _matchOver = true;
        if (_player != null) _player.ControlEnabled = false;
        if (_enemy != null) _enemy.ControlEnabled = false;
        Ctx.Audio.SetBreathing(0, 0f, false);
        Ctx.Audio.SetBreathing(1, 0f, false);
        Ctx.UI.HideCount();
        Ctx.UI.SetGetupProgress(-1f);
        Ctx.UI.ShowHint(false);
        Ctx.Cam.ResetTime();
    }

    public void DisposeFighters()
    {
        AbortMatch();
        DisposeFighter(ref _pChar);
        DisposeFighter(ref _eChar);
        _player = null; _enemy = null;
    }

    private void OnHitLanded(FighterBrain attacker, PunchDef def, float dmg, bool blocked)
    {
        if (attacker == _enemy && !blocked && dmg > 6f) _bot?.OnLandedClean();
        if (!blocked && dmg > 10f && Random.value < 0.4f) Ctx.Audio.PlayCrowdCheer();
    }

    private void OnBrainDown(FighterBrain b)
    {
        if (_matchOver) return;
        if (!_downed.Contains(b)) _downed.Add(b);
        if (!_counting && _phase == Phase.Fighting)
        {
            _countRoutine = StartCoroutine(CountRoutine());
        }
    }

    // ------------------------------------------------------------ match ----
    private IEnumerator MatchRoutine(int totalRounds, float roundSeconds)
    {
        var top = ArenaBuilder.PlatformTopY;
        _player.ResetForFight(new Vector3(-1.9f, top, 0), 63f);
        _enemy.ResetForFight(new Vector3(1.9f, top, 0), -63f);
        _player.ControlEnabled = false;
        _enemy.ControlEnabled = false;
        _phase = Phase.Intro;

        _ref.Teleport(new Vector3(0, top, -1.1f), new Vector3(0, top, 0.4f));
        _ref.SetPoseMode("idle");
        Ctx.Cam.ResumeFollowFight();
        Ctx.Cam.SetFightFocus(_player.PlanPosition, _enemy.PlanPosition);
        Ctx.Audio.SetCrowd("crowd_loop_1", 0.32f);
        Ctx.Audio.SetMusic("music_tension", 0.16f);
        Ctx.UI.UpdateHud(1, 1, 1, 1, roundSeconds, 0, totalRounds);
        ShowHintFor(9f);

        // referee instructions
        _ref.Face(new Vector3(_player.PlanPosition.x, top, 0));
        _ref.SetPoseMode("instruct");
        yield return new WaitForSeconds(1.6f);
        _ref.SetPoseMode("handsOff");
        yield return new WaitForSeconds(0.7f);
        _ref.SetPoseMode("idle");
        _ref.GoTo(new Vector3(0, top, -1.55f), 2.4f);

        for (int round = 1; round <= totalRounds && !_matchOver; round++)
        {
            _phase = Phase.Fighting;
            _player.ControlEnabled = true;
            _enemy.ControlEnabled = true;
            _player.Char.Pose.Play("idle", 0.15f);
            _enemy.Char.Pose.Play("idle", 0.15f);
            Ctx.Audio.PlayBell(false);

            float timer = roundSeconds;
            while (timer > 0f && !_matchOver)
            {
                if (_phase == Phase.Fighting)
                {
                    timer -= Time.deltaTime;
                    UpdateHudLive(timer, round, totalRounds);
                }
                yield return null;
                if (_matchOver) yield break;
            }
            if (_matchOver) yield break;

            // end of round
            _phase = Phase.Rest;
            _player.ControlEnabled = false;
            _enemy.ControlEnabled = false;
            _player.MoveInput = 0f; _enemy.MoveInput = 0f;
            _player.WantBlock = false; _enemy.WantBlock = false;
            Ctx.Audio.PlayBell(round == totalRounds);
            _ref.SetPoseMode("handsOff");
            Ctx.UI.UpdateHud(_player.HpFrac, _player.StaminaFrac, _enemy.HpFrac, _enemy.StaminaFrac, 0f, round - 1, totalRounds);

            if (round < totalRounds)
            {
                // walk to corners, recover
                yield return StartCoroutine(MoveToCorner(_player, new Vector3(-2.2f, top, 0)));
                yield return StartCoroutine(MoveToCorner(_enemy, new Vector3(2.2f, top, 0)));
                RecoverBetweenRounds(_player);
                RecoverBetweenRounds(_enemy);
                _ref.GoTo(new Vector3(0, top, -1.1f), 2.8f);
                _ref.Face(new Vector3(0, top, 0.5f));
                _ref.SetPoseMode("idle");
                yield return new WaitForSeconds(2.2f);
                _ref.SetPoseMode("instruct");
                yield return new WaitForSeconds(0.9f);
                _ref.SetPoseMode("idle");
                _ref.GoTo(new Vector3(0, top, -1.55f), 2.4f);
            }
        }

        if (!_matchOver)
        {
            // judges' decision
            float ps = _player.ScoreDamage - _player.Downs * 18f;
            float es = _enemy.ScoreDamage - _enemy.Downs * 18f;
            var winner = ps >= es ? _player : _enemy;
            var loser = winner == _player ? _enemy : _player;
            EndMatch(winner, loser, "ПОБЕДА", "РЕШЕНИЕМ СУДЕЙ");
        }
    }

    private void RecoverBetweenRounds(FighterBrain b)
    {
        if (b.IsDown) return;
        b.Hp = Mathf.Min(b.Data.HpMax, b.Hp + b.Data.HpMax * 0.12f);
        b.Stamina = b.Data.StaminaMax;
        b.Char.SetExpression(b.HpFrac < 0.4f ? "hurt" : "base");
        b.Char.Pose.Play("idle", 0.3f);
    }

    private IEnumerator MoveToCorner(FighterBrain b, Vector3 target)
    {
        b.Char.Pose.Play("walk", 0.15f);
        float guard = 4f;
        while (guard > 0f)
        {
            guard -= Time.unscaledDeltaTime;
            Vector3 p = b.PlanPosition;
            Vector3 to = target - p; to.y = 0f;
            float d = to.magnitude;
            if (d < 0.08f) break;
            Vector3 step = to.normalized * Mathf.Min(d, 1.7f * Time.deltaTime);
            b.SetPlanPosition(p + step);
            b.Char.transform.position = b.PlanPosition;
            yield return null;
        }
        b.Char.Pose.Play("idle", 0.2f);
    }

    // -------------------------------------------------------------- count --
    private IEnumerator CountRoutine()
    {
        _counting = true;
        _phase = Phase.Counting;
        // standing fighter backs off; downed keeps control for get-up input
        foreach (var b in _downed) { /* downed keeps input */ }
        var standing = _player.IsDown ? _enemy : _player;
        if (!standing.IsDown)
        {
            standing.ControlEnabled = false;
            standing.MoveInput = 0f;
            standing.WantBlock = false;
        }
        Ctx.Audio.CrowdExcitement(0.5f);

        var primary = _downed[0];
        // referee rushes to the fallen fighter's head (camera side)
        Vector3 head = primary.Char.HeadWorld();
        Vector3 countPos = new Vector3(head.x + (head.x < 0 ? 0.55f : -0.55f), ArenaBuilder.PlatformTopY, head.z - 0.85f);
        countPos.x = Mathf.Clamp(countPos.x, -3.4f, 3.4f);
        countPos.z = Mathf.Clamp(countPos.z, -2.4f, 2.4f);
        _ref.GoTo(countPos, 3.8f);
        _ref.Face(head);
        _ref.SetPoseMode("idle");

        float wait = 0f;
        while (!_ref.Arrived && wait < 1.5f)
        {
            wait += Time.unscaledDeltaTime;
            _ref.Face(primary.Char.HeadWorld());
            yield return null;
        }

        int stoodCount = 0;
        for (int n = 1; n <= 10; n++)
        {
            if (_matchOver) yield break;
            _ref.Face(primary.Char.HeadWorld());
            _ref.GestureCount(n);
            Ctx.UI.ShowCount(n);
            if (n == 5) _ref.SetPoseMode("kneel");
            else if (n > 1) _ref.SetPoseMode("pointHold");

            yield return new WaitForSeconds(1f);

            // who can stand now?
            var stillDown = new List<FighterBrain>();
            foreach (var b in _downed)
            {
                if (b.State == FighterState.Down && b.GetupProgress >= 1f && n >= 2 && b.Hp > 0f)
                {
                    b.BeginGetUp();
                    stoodCount++;
                    Ctx.Audio.PlayCrowdCheer();
                    if (b.IsPlayer) Ctx.Audio.PlayOneShot("crowd_cheer", 0.6f);
                }
                else if (b.State == FighterState.Down)
                {
                    stillDown.Add(b);
                }
            }
            _downed.Clear();
            _downed.AddRange(stillDown);

            if (_downed.Count == 0)
            {
                // everybody stood — resume
                Ctx.UI.HideCount();
                Ctx.UI.SetGetupProgress(-1f);
                _ref.SetPoseMode("idle");
                _ref.GoTo(new Vector3(0, ArenaBuilder.PlatformTopY, -1.55f), 2.6f);
                if (_player.ControlEnabled || true) { _player.ControlEnabled = true; _enemy.ControlEnabled = true; }
                _counting = false;
                _phase = Phase.Fighting;
                yield break;
            }
            primary = _downed[0];
        }

        // ten — knockout
        Ctx.UI.HideCount();
        Ctx.UI.SetGetupProgress(-1f);
        foreach (var b in _downed) b.ForceKoDown();
        var win = _downed.Contains(_player) && !_downed.Contains(_enemy) ? _enemy
                : _downed.Contains(_enemy) && !_downed.Contains(_player) ? _player
                : (_player.ScoreDamage >= _enemy.ScoreDamage ? _player : _enemy);
        var lose = win == _player ? _enemy : _player;
        if (win.IsDown && win.Hp > 0f) win.BeginGetUp();
        EndMatch(win, lose, "НОКАУТ", "НОКАУТ");
        _counting = false;
        _phase = Phase.Ended;
    }

    private void EndMatch(FighterBrain winner, FighterBrain loser, string title, string reason)
    {
        if (_matchOver) return;
        _matchOver = true;
        _phase = Phase.Ended;
        _player.ControlEnabled = false;
        _enemy.ControlEnabled = false;
        _player.MoveInput = 0f; _enemy.MoveInput = 0f;
        _player.WantBlock = false; _enemy.WantBlock = false;
        Ctx.Audio.PlayBell(true);
        Ctx.Audio.PlayCrowdCheer();
        Ctx.Cam.Slowmo(0.35f, 1.1f);
        Ctx.Audio.SetBreathing(0, 0f, false);
        Ctx.Audio.SetBreathing(1, 0f, false);
        StartCoroutine(EndCeremony(winner, loser, title, reason));
    }

    private IEnumerator EndCeremony(FighterBrain winner, FighterBrain loser, string title, string reason)
    {
        yield return new WaitForSeconds(0.7f);
        if (!loser.IsDown) loser.SetLose();
        yield return new WaitForSeconds(0.5f);
        if (!winner.IsDown) winner.SetCelebrate();

        // referee raises winner's hand
        Vector3 wp = winner.PlanPosition;
        Vector3 refPos = new Vector3(wp.x + (winner.Facing > 0 ? 0.05f : -0.05f), ArenaBuilder.PlatformTopY, wp.z - 0.75f);
        _ref.GoTo(refPos, 3f);
        _ref.Face(wp + new Vector3(0, 1.5f, 0));
        float w = 0f;
        while (!_ref.Arrived && w < 1.8f) { w += Time.unscaledDeltaTime; yield return null; }
        _ref.Face(new Vector3(wp.x, ArenaBuilder.PlatformTopY + 1.4f, wp.z - 3f)); // toward camera
        _ref.SetPoseMode("raise");
        winner.Char.SetExpression("smile");
        Ctx.Audio.PlayCrowdCheer();

        yield return new WaitForSeconds(2.4f);
        Ctx.UI.ShowResult(title, winner.Data.DisplayName.ToUpperInvariant(), reason);
        Ctx.UI.ShowScreen("hudResult");
        Ctx.Boot.NotifyResultShown();
    }

    // -------------------------------------------------------------- update -
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && MatchActive)
        {
            Ctx.Boot.QuitFightToMenu();
            return;
        }
        if (_player == null || _enemy == null) return;
        if (_phase == Phase.Idle || _phase == Phase.Ended) return;

        Ctx.Cam.SetFightFocus(_player.PlanPosition, _enemy.PlanPosition);

        // bot thinking (also while the player is down / counting)
        if (_bot != null) _bot.Tick(Time.deltaTime);

        // breathing audio by tiredness
        bool live = _phase == Phase.Fighting || _phase == Phase.Counting || _phase == Phase.Intro;
        Ctx.Audio.SetBreathing(0, 1f - _player.StaminaFrac, live && !(_phase == Phase.Counting && _player.IsDown));
        Ctx.Audio.SetBreathing(1, 1f - _enemy.StaminaFrac, live && !(_phase == Phase.Counting && _enemy.IsDown));

        // get-up bar for the human player
        if (_phase == Phase.Counting && _player.IsPlayer && _player.State == FighterState.Down)
        {
            Ctx.UI.SetGetupProgress(_player.GetupProgress);
        }
        else if (_phase == Phase.Counting && _enemy.IsDown && !_player.IsDown)
        {
            Ctx.UI.SetGetupProgress(-1f);
        }

        // referee watches from the side when not counting
        if (_phase == Phase.Fighting || _phase == Phase.Intro)
        {
            Vector3 mid = (_player.PlanPosition + _enemy.PlanPosition) * 0.5f;
            _ref.WatchFrom(new Vector3(Mathf.Clamp(mid.x + 1.15f, -3.2f, 3.2f), ArenaBuilder.PlatformTopY, -1.55f),
                new Vector3(mid.x, ArenaBuilder.PlatformTopY + 1.2f, 0));
        }

        if (_hintT > 0f)
        {
            _hintT -= Time.unscaledDeltaTime;
            if (_hintT <= 0f) Ctx.UI.ShowHint(false);
        }
    }

    private void ShowHintFor(float sec)
    {
        _hintT = sec;
        Ctx.UI.ShowHint(true);
    }

    private void UpdateHudLive(float timer, int round, int totalRounds)
    {
        Ctx.UI.UpdateHud(_player.HpFrac, _player.StaminaFrac, _enemy.HpFrac, _enemy.StaminaFrac, timer, round - 1, totalRounds);
    }
}
