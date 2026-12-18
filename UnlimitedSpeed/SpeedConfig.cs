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

        /// <summary>Limite vanilla des vaisseaux (MyGridPhysics.MAX).</summary>
        public const float VanillaShipLimit = 100f;

        /// <summary>Vitesse de course maximale par défaut d'un personnage (MaxSprintSpeed).</summary>
        public const float VanillaRunSpeed = 10f;

        /// <summary>Vitesse totale vanilla du jetpack : limite des vaisseaux + course.</summary>
        public const float VanillaPlayerLimit = VanillaShipLimit + VanillaRunSpeed;

        /// <summary>Version du format des réglages : les versions précédentes avaient des vitesses par défaut inventées.</summary>
        public const int CurrentVersion = 2;

        public int Version;

        public SpeedMode Mode = SpeedMode.Unlimited;

        public float GlobalSpeed = VanillaShipLimit;

        public float SmallGridSpeed = VanillaShipLimit;
        public float LargeGridSpeed = VanillaShipLimit;
        public float PlayerSpeed = VanillaPlayerLimit;

        public bool SmallGridUnlimited;
        public bool LargeGridUnlimited;
        public bool PlayerUnlimited;

        static string FilePath => Path.Combine(MyFileSystem.UserDataPath, "Storage", "UnlimitedSpeed.cfg");

        static SpeedConfig CreateDefault()
        {
            return new SpeedConfig { Version = CurrentVersion };
        }

        public static SpeedConfig Current { get; private set; } = CreateDefault();

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    using (var stream = File.OpenRead(FilePath))
                        Current = (SpeedConfig)new XmlSerializer(typeof(SpeedConfig)).Deserialize(stream) ?? CreateDefault();
                    // A config written before versioning has no <Version> element; its field stays 0 and
                    // gets migrated here. New configs are always created and saved with CurrentVersion.
                    if (Current.Version < CurrentVersion)
                        Migrate();
                }
                else
                {
                    Current = CreateDefault();
                }
            }
            catch (Exception e)
            {
                Plugin.Log("Unreadable config, using defaults: " + e.Message);
                Current = CreateDefault();
            }
        }

        /// <summary>
        /// Les anciennes configs contenaient des valeurs par défaut arbitraires (200/300/500/1000).
        /// On les remplace une fois par les vraies limites du jeu ; le mode choisi est conservé.
        /// </summary>
        static void Migrate()
        {
            Current.GlobalSpeed = VanillaShipLimit;
            Current.SmallGridSpeed = VanillaShipLimit;
            Current.LargeGridSpeed = VanillaShipLimit;
            Current.PlayerSpeed = VanillaPlayerLimit;
            Current.SmallGridUnlimited = false;
            Current.LargeGridUnlimited = false;
            Current.PlayerUnlimited = false;
            Current.Version = CurrentVersion;
            Save();
        }

        public static void Save()
        {
            try
            {
                Current.Version = CurrentVersion;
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

        /// <summary>Borne une vitesse entre 0 et le plafond du moteur.</summary>
        public static float Clamp(float value)
        {
            if (float.IsNaN(value)) return 0f;
            return Math.Max(0f, Math.Min(EngineMax, value));
        }
    }
}
