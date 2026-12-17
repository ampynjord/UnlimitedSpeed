using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Sandbox.Engine.Physics;
using Sandbox.Game.Entities;
using Sandbox.Game.Entities.Character;
using Sandbox.Game.Entities.Cube;
using Sandbox.Game.Multiplayer;
using Sandbox.Game.World;
using Sandbox.Graphics.GUI;
using VRage.Game;
using VRage.Plugins;
using VRage.Utils;

namespace UnlimitedSpeed
{
    /// <summary>
    /// Plugin Pulsar (Space Engineers 1) : retire ou règle la limite de vitesse
    /// des petits grids, grands grids et du joueur (jetpack).
    /// </summary>
    public class Plugin : IPlugin
    {
        public const string Name = "Unlimited Speed";

        Harmony harmony;

        public void Init(object gameInstance)
        {
            SpeedConfig.Load();
            harmony = new Harmony("UnlimitedSpeed");
            Patches.Apply(harmony);
            Log("Loaded, mode: " + SpeedConfig.Current.Mode);
        }

        public void Update()
        {
        }

        public void Dispose()
        {
            harmony?.UnpatchAll("UnlimitedSpeed");
            harmony = null;
        }

        /// <summary>Appelé par Pulsar via le bouton de configuration.</summary>
        public void OpenConfigDialog()
        {
            MyGuiSandbox.AddScreen(new ConfigScreen());
        }

        public static void Log(string message)
        {
            try
            {
                MyLog.Default?.WriteLineAndConsole("[" + Name + "] " + message);
            }
            catch
            {
                // journalisation best effort
            }
        }

        /// <summary>Réapplique la limite aux grids déjà chargés (sinon valable après rechargement).</summary>
        public static void RefreshLoadedGrids()
        {
            try
            {
                var hierarchy = MyGridPhysicalHierarchy.Static;
                foreach (var entity in new List<VRage.Game.Entity.MyEntity>(MyEntities.GetEntities()))
                {
                    var grid = entity as MyCubeGrid;
                    if (grid?.Physics?.RigidBody == null) continue;

                    // Comme MyCubeGrid.HierarchyUpdated : seuls les roots ont la limite par défaut,
                    // les sous-grids gardent la limite relâchée (10x) pour suivre leur parent.
                    if (hierarchy != null && hierarchy.GetRoot(grid) != grid)
                        grid.Physics.SetRelaxedRigidBodyMaxVelocities();
                    else
                        grid.Physics.SetDefaultRigidBodyMaxVelocities();
                }
            }
            catch (Exception e)
            {
                Log("Could not refresh loaded grids: " + e.Message);
            }
        }
    }

    static class Patches
    {
        static MethodInfo shipMax;
        static MethodInfo jetpackCharacter;

        public static void Apply(Harmony harmony)
        {
            var gridPhysics = AccessTools.TypeByName("Sandbox.Game.Entities.Cube.MyGridPhysics");
            shipMax = AccessTools.Method(gridPhysics, "ShipMaxLinearVelocity");

            Postfix(harmony, AccessTools.Method(gridPhysics, "LargeShipMaxLinearVelocity"), nameof(LargePostfix));
            Postfix(harmony, AccessTools.Method(gridPhysics, "SmallShipMaxLinearVelocity"), nameof(SmallPostfix));
            Postfix(harmony, shipMax, nameof(ShipPostfix));
            Postfix(harmony, AccessTools.Method(gridPhysics, "GetShipMaxLinearVelocity"), nameof(BySizePostfix));

            var dial = AccessTools.PropertyGetter(
                AccessTools.TypeByName("Sandbox.Game.GUI.MyStatControlledEntitySpeed"), "MaxValue");
            Postfix(harmony, dial, nameof(DialPostfix));

            // Joueur / jetpack : seul le jetpack utilise la limite joueur. MyCharacterProxy
            // garde la limite absolue vanilla (limite du grid le plus rapide + vitesse relative)
            // via ShipPostfix, pour qu'un personnage puisse suivre un vaisseau plus rapide que lui.
            var transpiler = new HarmonyMethod(typeof(Patches), nameof(PlayerTranspiler));
            foreach (var typeName in new[]
            {
                "Sandbox.Game.EntityComponents.MyJetpackThrustComponent",
            })
            {
                var type = AccessTools.TypeByName(typeName);
                if (type == null)
                {
                    Plugin.Log("Type not found: " + typeName);
                    continue;
                }

                jetpackCharacter = AccessTools.PropertyGetter(type, "Character");
                if (jetpackCharacter == null)
                {
                    Plugin.Log("Character getter not found on " + typeName);
                    continue;
                }

                foreach (var method in AccessTools.GetDeclaredMethods(type))
                {
                    if (!CallsShipMax(method)) continue;
                    try
                    {
                        harmony.Patch(method, transpiler: transpiler);
                    }
                    catch (Exception e)
                    {
                        Plugin.Log("Player patch failed on " + method.Name + ": " + e.Message);
                    }
                }
            }
        }

        static void Postfix(Harmony harmony, MethodInfo target, string postfix)
        {
            if (target == null)
            {
                Plugin.Log("Method not found for " + postfix);
                return;
            }
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(Patches), postfix));
        }

        static bool CallsShipMax(MethodInfo method)
        {
            if (method.IsAbstract || shipMax == null) return false;
            byte[] il;
            try { il = method.GetMethodBody()?.GetILAsByteArray(); }
            catch { return false; }
            if (il == null) return false;

            byte[] token = BitConverter.GetBytes(shipMax.MetadataToken);
            for (int i = 0; i + 4 < il.Length; i++)
            {
                if (il[i] == 0x28 && il[i + 1] == token[0] && il[i + 2] == token[1]
                    && il[i + 3] == token[2] && il[i + 4] == token[3])
                    return true;
            }
            return false;
        }

        static void LargePostfix(ref float __result)
        {
            if (!Sync.IsServer) return;
            __result = SpeedConfig.Current.Resolve(SpeedCategory.LargeGrid, __result);
        }

        static void SmallPostfix(ref float __result)
        {
            if (!Sync.IsServer) return;
            __result = SpeedConfig.Current.Resolve(SpeedCategory.SmallGrid, __result);
        }

        static void ShipPostfix(ref float __result)
        {
            var config = SpeedConfig.Current;
            if (!Sync.IsServer || config.Mode == SpeedMode.Vanilla) return;
            __result = Math.Max(
                config.Resolve(SpeedCategory.LargeGrid, __result),
                config.Resolve(SpeedCategory.SmallGrid, __result));
        }

        static void BySizePostfix(MyCubeSize size, ref float __result)
        {
            if (!Sync.IsServer) return;
            __result = SpeedConfig.Current.Resolve(
                size == MyCubeSize.Large ? SpeedCategory.LargeGrid : SpeedCategory.SmallGrid, __result);
        }

        /// <summary>Vitesse de course max du personnage : le jeu l'ajoute à la limite des vaisseaux.</summary>
        static float RunSpeed(MyCharacter character)
        {
            var definition = character?.Definition;
            return definition == null
                ? 0f
                : Math.Max(definition.MaxSprintSpeed, Math.Max(definition.MaxRunSpeed, definition.MaxBackrunSpeed));
        }

        /// <summary>Vitesse totale max du joueur (jetpack compris) dans le mode courant.</summary>
        static float PlayerTotalLimit(MyCharacter character)
        {
            var config = SpeedConfig.Current;
            float limit = config.Resolve(SpeedCategory.Player, 0f);
            return limit >= SpeedConfig.EngineMax ? limit : Math.Max(0f, limit - RunSpeed(character));
        }

        /// <summary>
        /// Remplace MyGridPhysics.ShipMaxLinearVelocity() dans le code du personnage.
        /// Le jeu y ajoute la vitesse de course : on la retranche pour que la valeur saisie soit la vitesse totale,
        /// sans jamais descendre sous la limite du grid le plus rapide (sinon un personnage dans un vaisseau plus
        /// rapide que la limite joueur serait ramené à cette limite absolue et ne pourrait plus suivre).
        /// </summary>
        public static float PlayerLimit(MyCharacter character)
        {
            var config = SpeedConfig.Current;
            float shipMax = MyGridPhysics.ShipMaxLinearVelocity();
            // En mode Vanilla (ou client d'un serveur distant), on garde la valeur d'origine.
            if (!Sync.IsServer || config.Mode == SpeedMode.Vanilla)
                return shipMax;
            return Math.Max(PlayerTotalLimit(character), shipMax);
        }

        /// <summary>Échelle du cadran de vitesse : limite de l'entité contrôlée (vaisseau ou joueur).</summary>
        static void DialPostfix(ref float __result)
        {
            var config = SpeedConfig.Current;
            if (!Sync.IsServer || config.Mode == SpeedMode.Vanilla) return;

            var entity = MySession.Static?.ControlledEntity?.Entity;
            if (entity is MyCubeBlock block)
            {
                var category = block.CubeGrid.GridSizeEnum == MyCubeSize.Large
                    ? SpeedCategory.LargeGrid
                    : SpeedCategory.SmallGrid;
                __result = config.Resolve(category, __result) + 7f;
            }
            else if (entity is MyCharacter character)
            {
                __result = PlayerTotalLimit(character) + 7f;
            }
        }

        static IEnumerable<CodeInstruction> PlayerTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var replacement = AccessTools.Method(typeof(Patches), nameof(PlayerLimit));
            foreach (var instruction in instructions)
            {
                if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
                    && instruction.operand is MethodInfo method && method == shipMax)
                {
                    // Pousse le personnage propriétaire du jetpack avant l'appel à PlayerLimit(MyCharacter).
                    var loadComponent = new CodeInstruction(OpCodes.Ldarg_0);
                    loadComponent.labels.AddRange(instruction.labels);
                    loadComponent.blocks.AddRange(instruction.blocks);
                    yield return loadComponent;
                    yield return new CodeInstruction(OpCodes.Call, jetpackCharacter);
                    yield return new CodeInstruction(OpCodes.Call, replacement);
                    continue;
                }
                yield return instruction;
            }
        }
    }
}
