using System;
using System.IO;
using System.Xml.Serialization;
using VRage.FileSystem;

namespace UnlimitedSpeed
{
    public enum SpeedMode
    {
        /// <summary>Limites du jeu inchangées.</summary>
        Vanilla,
        /// <summary>Aucune limite (plafond technique du moteur).</summary>
        Unlimited,
        /// <summary>Une seule limite pour tout (petits/grands vaisseaux, joueur).</summary>
        Global,
        /// <summary>Limite séparée par catégorie.</summary>
        PerCategory,
    }

    public enum SpeedCategory
    {
        SmallGrid,
        LargeGrid,
        Player,
    }

    public class SpeedConfig
    {
        /// <summary>Plafond codé en dur dans le jeu (MyGridPhysics) : ~0,5 c.</summary>
        public const float EngineMax = 149896220f;

        public SpeedMode Mode = SpeedMode.Unlimited;

        public float GlobalSpeed = 1000f;

        public float SmallGridSpeed = 500f;
        public float LargeGridSpeed = 300f;
        public float PlayerSpeed = 500f;

        public bool SmallGridUnlimited;
        public bool LargeGridUnlimited;
        public bool PlayerUnlimited;

        static string FilePath => Path.Combine(MyFileSystem.UserDataPath, "Storage", "UnlimitedSpeed.cfg");

        public static SpeedConfig Current { get; private set; } = new SpeedConfig();

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    using (var stream = File.OpenRead(FilePath))
                        Current = (SpeedConfig)new XmlSerializer(typeof(SpeedConfig)).Deserialize(stream);
                }
            }
            catch (Exception e)
            {
                Plugin.Log("Unreadable config, using defaults: " + e.Message);
                Current = new SpeedConfig();
            }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                using (var stream = File.Create(FilePath))
                    new XmlSerializer(typeof(SpeedConfig)).Serialize(stream, Current);
            }
            catch (Exception e)
            {
                Plugin.Log("Could not save config: " + e.Message);
            }
        }

        /// <summary>Limite du grid le plus rapide dans le mode courant (EngineMax si un grid est illimité).</summary>
        public float FastestGridLimit()
        {
            switch (Mode)
            {
                case SpeedMode.Unlimited:
                    return EngineMax;
                case SpeedMode.Global:
                    return Clamp(GlobalSpeed);
                case SpeedMode.PerCategory:
                    return Math.Max(
                        SmallGridUnlimited ? EngineMax : Clamp(SmallGridSpeed),
                        LargeGridUnlimited ? EngineMax : Clamp(LargeGridSpeed));
                default:
                    return 0f;
            }
        }

        /// <summary>Retourne la limite à appliquer, <paramref name="vanilla"/> étant celle du jeu.</summary>
        public float Resolve(SpeedCategory category, float vanilla)
        {
            switch (Mode)
            {
                case SpeedMode.Unlimited:
                    return EngineMax;
                case SpeedMode.Global:
                    return Clamp(GlobalSpeed);
                case SpeedMode.PerCategory:
                    switch (category)
                    {
                        case SpeedCategory.SmallGrid: return SmallGridUnlimited ? EngineMax : Clamp(SmallGridSpeed);
                        case SpeedCategory.LargeGrid: return LargeGridUnlimited ? EngineMax : Clamp(LargeGridSpeed);
                        default:
                            // La limite joueur ne descend jamais sous celle du grid le plus rapide :
                            // sinon un personnage ne pourrait plus suivre un vaisseau plus rapide que lui.
                            return PlayerUnlimited ? EngineMax : Math.Max(Clamp(PlayerSpeed), FastestGridLimit());
                    }
                default:
                    return vanilla;
            }
        }

        static float Clamp(float value)
        {
            if (float.IsNaN(value)) return 0f;
            return Math.Max(0f, Math.Min(EngineMax, value));
        }
    }
}
