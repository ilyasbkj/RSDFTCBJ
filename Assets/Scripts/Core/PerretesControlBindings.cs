using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Perretes.Core
{
    public enum DogControlAction
    {
        MoveLeft = 0,
        MoveRight = 1,
        Jump = 2,
        Crouch = 3,
        BasicAttack = 4,
        Special = 5,
        Heal = 6
    }

    /// <summary>
    /// Gestiona y persiste (PlayerPrefs) los controles configurables de Jugador 1 y Jugador 2
    /// desde el menu de Ajustes. Usado por DogFighterMovement25D y DogCombatController.
    /// </summary>
    public static class PerretesControlBindings
    {
        private const string PrefPrefix = "Perretes_Key_P";

        public static event Action OnBindingsChanged;

        public static Key GetDefaultKey(int playerSlot1Or2, DogControlAction action)
        {
            if (playerSlot1Or2 == 2)
            {
                switch (action)
                {
                    case DogControlAction.MoveLeft: return Key.LeftArrow;
                    case DogControlAction.MoveRight: return Key.RightArrow;
                    case DogControlAction.Jump: return Key.UpArrow;
                    case DogControlAction.Crouch: return Key.DownArrow;
                    case DogControlAction.BasicAttack: return Key.Numpad1;
                    case DogControlAction.Special: return Key.Numpad2;
                    case DogControlAction.Heal: return Key.Numpad3;
                }
            }

            switch (action)
            {
                case DogControlAction.MoveLeft: return Key.A;
                case DogControlAction.MoveRight: return Key.D;
                case DogControlAction.Jump: return Key.Space;
                case DogControlAction.Crouch: return Key.S;
                case DogControlAction.BasicAttack: return Key.J;
                case DogControlAction.Special: return Key.K;
                case DogControlAction.Heal: return Key.L;
                default: return Key.None;
            }
        }

        public static Key GetKey(int playerSlot1Or2, DogControlAction action)
        {
            int slot = playerSlot1Or2 == 2 ? 2 : 1;
            Key def = GetDefaultKey(slot, action);
            string prefKey = $"{PrefPrefix}{slot}_{action}";
            int saved = PlayerPrefs.GetInt(prefKey, (int)def);
            if (Enum.IsDefined(typeof(Key), saved) && (Key)saved != Key.None)
            {
                return (Key)saved;
            }
            return def;
        }

        public static void SetKey(int playerSlot1Or2, DogControlAction action, Key newKey)
        {
            if (newKey == Key.None || newKey == Key.Escape) return;
            int slot = playerSlot1Or2 == 2 ? 2 : 1;
            string prefKey = $"{PrefPrefix}{slot}_{action}";
            PlayerPrefs.SetInt(prefKey, (int)newKey);
            PlayerPrefs.Save();
            OnBindingsChanged?.Invoke();
        }

        public static void ResetDefaults()
        {
            for (int slot = 1; slot <= 2; slot++)
            {
                foreach (DogControlAction act in Enum.GetValues(typeof(DogControlAction)))
                {
                    string prefKey = $"{PrefPrefix}{slot}_{act}";
                    PlayerPrefs.DeleteKey(prefKey);
                }
            }
            PlayerPrefs.Save();
            OnBindingsChanged?.Invoke();
        }

        public static bool IsPressed(Keyboard kb, int playerSlot1Or2, DogControlAction action)
        {
            if (kb == null) return false;
            Key k = GetKey(playerSlot1Or2, action);
            return k != Key.None && kb[k].isPressed;
        }

        public static bool WasPressedThisFrame(Keyboard kb, int playerSlot1Or2, DogControlAction action)
        {
            if (kb == null) return false;
            Key k = GetKey(playerSlot1Or2, action);
            return k != Key.None && kb[k].wasPressedThisFrame;
        }

        public static string GetActionDisplayName(DogControlAction action)
        {
            switch (action)
            {
                case DogControlAction.MoveLeft: return "MOVER IZQUIERDA";
                case DogControlAction.MoveRight: return "MOVER DERECHA";
                case DogControlAction.Jump: return "SALTAR / DOBLE SALTO";
                case DogControlAction.Crouch: return "AGACHARSE / CAER";
                case DogControlAction.BasicAttack: return "MORDER (BÁSICO)";
                case DogControlAction.Special: return "HABILIDAD ESPECIAL";
                case DogControlAction.Heal: return "CURARSE (PORRO)";
                default: return action.ToString();
            }
        }

        public static string GetPrettyKeyName(Key key)
        {
            switch (key)
            {
                case Key.Space: return "ESPACIO";
                case Key.LeftArrow: return "FLECHA IZQ";
                case Key.RightArrow: return "FLECHA DER";
                case Key.UpArrow: return "FLECHA ARR";
                case Key.DownArrow: return "FLECHA ABA";
                case Key.LeftShift: return "SHIFT IZQ";
                case Key.RightShift: return "SHIFT DER";
                case Key.LeftCtrl: return "CTRL IZQ";
                case Key.RightCtrl: return "CTRL DER";
                case Key.Numpad0: return "NUM 0";
                case Key.Numpad1: return "NUM 1";
                case Key.Numpad2: return "NUM 2";
                case Key.Numpad3: return "NUM 3";
                case Key.Numpad4: return "NUM 4";
                case Key.Numpad5: return "NUM 5";
                case Key.Numpad6: return "NUM 6";
                case Key.Numpad7: return "NUM 7";
                case Key.Numpad8: return "NUM 8";
                case Key.Numpad9: return "NUM 9";
                case Key.Enter: return "ENTER";
                default: return key.ToString().ToUpperInvariant();
            }
        }

        public static string GetControlsHintSummary()
        {
            string l = GetPrettyKeyName(GetKey(1, DogControlAction.MoveLeft));
            string r = GetPrettyKeyName(GetKey(1, DogControlAction.MoveRight));
            string jmp = GetPrettyKeyName(GetKey(1, DogControlAction.Jump));
            string atk = GetPrettyKeyName(GetKey(1, DogControlAction.BasicAttack));
            string spc = GetPrettyKeyName(GetKey(1, DogControlAction.Special));
            string heal = GetPrettyKeyName(GetKey(1, DogControlAction.Heal));
            return $"MOVER: {l}/{r} · DASH: Shift/2x · SALTO x2: {jmp} · ATACAR: {atk} · ESPECIAL: {spc} · CURAR: {heal}";
        }
    }
}
