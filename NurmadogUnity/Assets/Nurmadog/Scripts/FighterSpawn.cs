using UnityEngine;

namespace Nurmadog
{
    /// <summary>Instantiates a fighter from Resources/Characters and wires up bones, clips and ragdoll.</summary>
    public static class FighterSpawn
    {
        public static Fighter Spawn(string id, Vector3 pos, Quaternion rot, bool isPlayer)
        {
            var prefab = Resources.Load<GameObject>(Config.CharacterPath + id);
            GameObject go;
            if (prefab != null) go = Object.Instantiate(prefab, pos, rot);
            else
            {
                go = new GameObject("Fighter_" + id, typeof(Transform));
                go.transform.position = pos;
                go.transform.rotation = rot;
                var visuals = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                visuals.name = "FallbackVisual";
                visuals.transform.SetParent(go.transform, false);
                visuals.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                visuals.transform.localScale = new Vector3(0.7f, 0.95f, 0.7f);
            }
            go.name = id;

            var f = go.GetComponent<Fighter>();
            if (f == null) f = go.AddComponent<Fighter>();
            f.fighterId = id;
            f.isPlayer = isPlayer;
            f.isReferee = id == Config.Referee;

            f.hips = FindDeep(go.transform, "mixamorig:Hips");
            f.chest = FindDeep(go.transform, "mixamorig:Spine2") ?? FindDeep(go.transform, "mixamorig:Spine");
            f.head = FindDeep(go.transform, "mixamorig:Head");
            f.handL = FindDeep(go.transform, "mixamorig:LeftHand");
            f.handR = FindDeep(go.transform, "mixamorig:RightHand");
            f.bodyCenter = f.chest != null ? f.chest : (f.hips != null ? f.hips : go.transform);

            ApplyDefaults(f, id);
            f.EnsureClips();

            var rd = go.GetComponent<RagdollController>();
            if (rd == null) rd = go.AddComponent<RagdollController>();
            rd.PrepareFromRig(f);

            return f;
        }

        public static void ApplyDefaults(Fighter f, string id)
        {
            float power = 1f;
            float hp = Config.MaxHP;
            float stamina = Config.MaxStamina;
            switch (id)
            {
                case Config.Beliy: power = 0.85f; hp = 1080f; stamina = 112f; break;
                case Config.Shram: power = 1.15f; hp = 1320f; stamina = 92f; break;
                case Config.Sery: power = 1.0f; hp = 1200f; stamina = 100f; break;
                default: power = 1.0f; hp = 1200f; stamina = 100f; break;
            }
            f.powerScale = power;
            f.maxHp = hp; f.hp = hp;
            f.maxStamina = stamina; f.stamina = stamina;

            if (f.punches == null || f.punches.Length != 6) f.punches = new PunchSlot[6];
            string[] states =
            {
                Config.U_PunchLeftStraight, Config.U_PunchLeftHook, Config.U_PunchLeftUppercut,
                Config.U_PunchRightStraight, Config.U_PunchRightHook, Config.U_PunchRightUppercut
            };
            float[] dmg = { 62f, 78f, 92f, 66f, 82f, 96f };
            float[] cost = { 9f, 12f, 15f, 9f, 12f, 15f };
            float[] reach = { 1.32f, 1.18f, 1.12f, 1.36f, 1.2f, 1.14f };
            float[] impact = { 0.42f, 0.45f, 0.5f, 0.42f, 0.45f, 0.5f };
            float[] stun = { 26f, 34f, 44f, 27f, 35f, 46f };
            float[] push = { 0.16f, 0.2f, 0.26f, 0.17f, 0.21f, 0.27f };
            for (int i = 0; i < 6; i++)
            {
                if (f.punches[i] == null) f.punches[i] = new PunchSlot();
                f.punches[i].stateName = states[i];
                f.punches[i].damage = dmg[i];
                f.punches[i].staminaCost = cost[i];
                f.punches[i].reach = reach[i];
                f.punches[i].impactNormalizedTime = impact[i];
                f.punches[i].stun = stun[i];
                f.punches[i].pushback = push[i];
            }
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindDeep(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
