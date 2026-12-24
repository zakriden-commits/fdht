using UnityEngine;

namespace Nurmadog
{
    /// <summary>Maps the keyboard (1-6 punches, Space get-up) onto a player Fighter.</summary>
    [RequireComponent(typeof(Fighter))]
    public class PlayerController : MonoBehaviour
    {
        private Fighter fighter;
        private bool moveEnabled = true;

        private void Awake()
        {
            fighter = GetComponent<Fighter>();
        }

        public void SetMoveEnabled(bool v) { moveEnabled = v; }

        private void Update()
        {
            if (fighter == null || !fighter.isPlayer) return;
            if (fighter.isKO) return;

            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) fighter.QueuePunch(1);
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) fighter.QueuePunch(2);
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) fighter.QueuePunch(3);
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) fighter.QueuePunch(4);
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) fighter.QueuePunch(5);
            if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) fighter.QueuePunch(6);

            if (Input.GetKeyDown(KeyCode.LeftShift)) fighter.SetBlock(true);
            if (Input.GetKeyUp(KeyCode.LeftShift)) fighter.SetBlock(false);

            if (fighter.isKnockedDown) return;   // FightManager owns the ten-count get-up

            if (!moveEnabled || fighter.IsBusy) return;

            float x = Input.GetAxisRaw("Horizontal");
            float forward = x * fighter.facing;
            fighter.SetLocomotion(forward * (fighter.isTired ? 0.7f : 1f));
            if (Mathf.Abs(x) > 0.05f)
            {
                Vector3 delta = new Vector3(x, 0f, 0f) * Time.deltaTime * fighter.walkSpeed;
                fighter.transform.position += delta;
            }
        }
    }
}
