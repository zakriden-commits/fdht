using UnityEngine;

namespace Nurmadog
{
    public static class Config
    {
        public const string GameTitle = "Nurmadog";

        // Character ids (must match the FBX file names in Resources/Characters)
        public const string Beliy = "Beliy";
        public const string Shram = "Shram";
        public const string Sery = "Sery";
        public const string Referee = "Referee";

        public static readonly string[] FighterIds = { Beliy, Shram, Sery };

        public static string FighterName(string id) => GetDisplayName(id);

        public static string GetDisplayName(string id)
        {
            switch (id)
            {
                case Beliy: return "Беля";
                case Shram: return "Шрам";
                case Sery: return "Серый";
                case Referee: return "Судя";
                default: return id;
            }
        }

        // Animation state names (Base layer)
        public const string A_IdleFight = "idle_fight";
        public const string A_IdleNormal = "idle_normal";
        public const string A_WalkForward = "walk_forward";
        public const string A_WalkBackward = "walk_backward";
        public const string A_WalkLeft = "walk_left";
        public const string A_WalkRight = "walk_right";
        public const string A_RunForward = "run_forward";
        public const string A_RunBackward = "run_backward";
        public const string A_TiredIdle = "tired_idle";
        public const string A_Block = "block";
        public const string A_HitHead = "hit_head";
        public const string A_HitHeavy = "hit_heavy";
        public const string A_Knockdown = "knockdown";
        public const string A_FallForward = "fall_forward";
        public const string A_Lying = "lying";
        public const string A_Getup = "getup";
        public const string A_GetupQuick = "getup_quick";
        public const string A_Celebrate = "celebrate_flip";
        public const string A_Sit = "sit_idle";
        public const string A_KO = "ko";
        public const string A_RefereeIdle = "referee_idle";

        // Upper body layer
        public const string U_PunchLeftStraight = "u_punch_left_straight";
        public const string U_PunchRightStraight = "u_punch_right_straight";
        public const string U_PunchLeftHook = "u_punch_left_hook";
        public const string U_PunchRightHook = "u_punch_right_hook";
        public const string U_PunchLeftUppercut = "u_punch_left_uppercut";
        public const string U_PunchRightUppercut = "u_punch_right_uppercut";
        public const string U_HitHead = "u_hit_head";
        public const string U_Block = "u_block";

        // Punch ids used by the keyboard 1..6
        public const int PunchLeftStraight = 1;
        public const int PunchLeftHook = 2;
        public const int PunchLeftUppercut = 3;
        public const int PunchRightStraight = 4;
        public const int PunchRightHook = 5;
        public const int PunchRightUppercut = 6;

        public static string GetUpperState(int punchId)
        {
            switch (punchId)
            {
                case PunchLeftStraight: return U_PunchLeftStraight;
                case PunchLeftHook: return U_PunchLeftHook;
                case PunchLeftUppercut: return U_PunchLeftUppercut;
                case PunchRightStraight: return U_PunchRightStraight;
                case PunchRightHook: return U_PunchRightHook;
                case PunchRightUppercut: return U_PunchRightUppercut;
                default: return U_PunchLeftStraight;
            }
        }

        // Round rules
        public const int RoundCountShort = 3;
        public const int RoundCountLong = 5;
        public const float RoundTimeShort = 60f;
        public const float RoundTimeLong = 90f;

        // Combat tuning
        public const float MaxHP = 1200f;
        public const float MaxStamina = 100f;
        public const float MaxStun = 100f;
        public const float WalkSpeed = 1.7f;
        public const float BackSpeed = 1.3f;
        public const float PunchRange = 1.35f;
        public const float PunchMinStamina = 8f;
        public const float BlockDamageScale = 0.22f;
        public const float BlockStaminaDrain = 6f;
        public const float StaminaRegen = 11f;
        public const float TiredThreshold = 28f;
        public const float GetupBaseChance = 0.72f;
        public const int CountSeconds = 10;

        // Asset paths
        public const string CharacterPath = "Characters/";
        public const string AnimationPath = "Animations/";
        public const string AudioPath = "Audio/";
        public const string TexturePath = "Textures/";
    }
}
