using System;
using UnityEngine;

namespace Perretes.Networking
{
    public enum DogCharacterId : byte
    {
        Lola = 0,   // Labrador (Tanque / Soporte - Libro somnifero + Porro curativo)
        Dafne = 1,  // Chihuahua (Asesina / Veloz - Hitbox pequena + nervio puro)
        Custom01 = 2,
        Custom02 = 3,
        Custom03 = 4,
        Custom04 = 5,
        Custom05 = 6,
        Custom06 = 7,
        Custom07 = 8,
        Custom08 = 9,
        Custom09 = 10,
        Custom10 = 11,
        Suneo = 12,
        Samuelete = 13,
        Director = 14
    }

    public enum DogFighterClass
    {
        All = 0,
        Tank = 1,
        Assassin = 2,
        Mage = 3
    }

    public enum PerretesGameMode
    {
        None = 0,
        LocalTwoPlayer = 1,
        Training = 2,
        OnlineHost = 3,
        OnlineClient = 4
    }

    public enum PerretesMatchRuleMode : byte
    {
        Normal = 0,
        Cadenas = 1
    }

    [Serializable]
    public struct DogCharacterEntry
    {
        public DogCharacterId Id;
        public string DisplayName;
        public string BreedLabel;
        public DogFighterClass FighterClass;
        public string ClassDisplayLabel;
        [TextArea(2, 3)]
        public string Description;
        public string MovesSummary;
        [Range(1, 10)] public int StatPower;
        [Range(1, 10)] public int StatSpeed;
        [Range(1, 10)] public int StatTankiness;
        public int MasteryLevel;
        public Color ThemeColor;
        public Color SecondaryColor;
        public GameObject FighterPrefab;
    }

    [Serializable]
    public struct PerretesArenaEntry
    {
        public string SceneName;
        public string DisplayName;
        public string Subtitle;
        public Color PrimaryColor;
        public Color AccentColor;
    }
}
