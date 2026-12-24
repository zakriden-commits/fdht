using UnityEngine;

/// <summary>
/// The bald, bearded referee in the "Судья" suit. Follows the action from a
/// safe spot, rushes to knockdowns, counts 1..10 with voice + gestures and
/// raises the winner's hand at the end.
/// </summary>
public class Referee
{
    public CharacterInstance Char { get; private set; }
    private Vector3 _pos;
    private Vector3 _target;
    private Vector3 _facePoint;
    private float _speed = 2.2f;
    private string _poseMode = "refIdle";
    private bool _moving;

    public bool Arrived => Vector2.Distance(new Vector2(_pos.x, _pos.z), new Vector2(_target.x, _target.z)) < 0.18f;

    public void Init(CharacterInstance ch)
    {
        Char = ch;
        _pos = ch.transform.position;
        _target = _pos;
        _facePoint = _pos + Vector3.forward;
        Char.Pose.Play("refIdle", 0.1f);
        Char.SetExpression("base");
    }

    public void Teleport(Vector3 pos, Vector3 faceTo)
    {
        _pos = pos; _target = pos; _facePoint = faceTo;
        Char.transform.position = pos;
        FaceImmediate(faceTo);
        Char.Pose.Play("refIdle", 0.05f);
        _poseMode = "refIdle";
    }

    public void GoTo(Vector3 pos, float speed = 2.6f)
    {
        _target = pos;
        _speed = speed;
    }

    public void WatchFrom(Vector3 pos, Vector3 faceTo)
    {
        _target = pos;
        _facePoint = faceTo;
        _speed = 2.2f;
    }

    public void Face(Vector3 point) { _facePoint = point; }

    public void SetPoseMode(string mode)
    {
        _poseMode = mode;
        if (!_moving) ApplyModePose();
    }

    private void ApplyModePose()
    {
        switch (_poseMode)
        {
            case "instruct": Char.Pose.Play("refInstruct", 0.18f); break;
            case "handsOff": Char.Pose.Play("refHandsOff", 0.18f); break;
            case "kneel": Char.Pose.Play("refKneel", 0.3f); break;
            case "raise": Char.Pose.Play("refRaise", 0.3f); break;
            case "pointHold": Char.Pose.Play("refPointHold", 0.16f); break;
            default: Char.Pose.Play("refIdle", 0.25f); break;
        }
    }

    /// One count stab: voice + pointing gesture.
    public void GestureCount(int n)
    {
        Ctx.Audio.PlayCountVoice(n);
        Char.Pose.Play("refPoint", 0.1f);
        // follow with hold pose shortly after (engine keeps last pose anyway)
    }

    public void Update(float dt)
    {
        if (Char == null) return;
        Vector3 to = _target - _pos;
        to.y = 0f;
        float dist = to.magnitude;
        _moving = dist > 0.12f;
        if (_moving)
        {
            Vector3 step = to.normalized * Mathf.Min(dist, _speed * dt);
            _pos += step;
            _facePoint = _pos + to.normalized * 2f;
            if (Char.Pose.CurrentClipName != "refWalk")
                Char.Pose.Play("refWalk", 0.15f, Mathf.Clamp(_speed * 0.55f, 0.8f, 1.6f));
        }
        else if (Char.Pose.CurrentClipName == "refWalk")
        {
            ApplyModePose();
        }
        _pos.y = ArenaBuilder.PlatformTopY;
        Char.transform.position = _pos;

        // face the point of interest
        Vector3 dir = _facePoint - _pos;
        if (dir.sqrMagnitude > 0.001f)
        {
            float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Quaternion target = Quaternion.Euler(0, targetYaw, 0);
            Char.transform.rotation = Quaternion.Slerp(Char.transform.rotation, target, 1f - Mathf.Exp(-dt * 8f));
        }
    }

    private void FaceImmediate(Vector3 point)
    {
        Vector3 dir = point - _pos;
        if (dir.sqrMagnitude < 0.001f) return;
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        Char.transform.rotation = Quaternion.Euler(0, yaw, 0);
    }

    public Vector3 Position => _pos;
}
