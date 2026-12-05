using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesOllama
{
    [BepInPlugin(Guid, "Casualties Ollama Agent v2", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.vector.casualties.ollama2";
        public const string Version = "2.2.0";

        public static Plugin Instance;
        public static ManualLogSource Log;

        public AiSettings Cfg;
        public MemoryStore Mem;
        public RateLimiter Limiter;
        public Agent Agent;
        public GuiWindow Gui;
        public string DataDir;

        KeyCode guiKey = KeyCode.F8, toggleKey = KeyCode.F9, stopKey = KeyCode.F10, pointerKey = KeyCode.F7;
        public KeyCode GuiKey { get { return guiKey; } }
        public KeyCode ToggleKey { get { return toggleKey; } }
        public KeyCode StopKey { get { return stopKey; } }
        public KeyCode PointerKey { get { return pointerKey; } }

        void Awake()
        {
            Instance = this;
            Log = Logger;
            gameObject.hideFlags = HideFlags.HideAndDontSave;

            DataDir = Path.Combine(Paths.ConfigPath, "CasualtiesOllama");   // same folder as v1: settings carry over
            Directory.CreateDirectory(DataDir);

            Cfg = AiSettings.Load(DataDir);
            Limiter = new RateLimiter();
            Mem = new MemoryStore(DataDir, Cfg.MemoryProfile);
            Agent = new Agent(this);
            Gui = new GuiWindow(this);
            ParseKeys();

            var harmony = new Harmony(Guid);
            Type[] patches = { typeof(Patch_Update), typeof(Patch_HandleInput), typeof(Patch_PointerOverUI), typeof(Patch_PointerOverUIList), typeof(Patch_Alert), typeof(Patch_PauseHandler) };
            foreach (var t in patches)
            {
                try { harmony.PatchAll(t); }
                catch (Exception e) { Log.LogError("Patch failed for " + t.Name + ": " + e.Message); }
            }
            try { DamageHooks.Install(harmony); } catch (Exception e) { Log.LogWarning("Damage hooks: " + e.Message); }

            Log.LogInfo("Casualties Ollama Agent v" + Version + " loaded. Data folder: " + DataDir + ". Multiplayer mod: " + (MP.Present ? "found" : "not found (yet)"));
        }

        public void ParseKeys()
        {
            guiKey = Key(Cfg.GuiKey, KeyCode.F8);
            toggleKey = Key(Cfg.ToggleKey, KeyCode.F9);
            stopKey = Key(Cfg.StopKey, KeyCode.F10);
            pointerKey = Key(Cfg.PointerKey, KeyCode.F7);
        }

        static KeyCode Key(string name, KeyCode fallback)
        {
            KeyCode k;
            if (!string.IsNullOrWhiteSpace(name) && Enum.TryParse(name.Trim(), true, out k) && k != KeyCode.None) return k;
            if (!string.IsNullOrWhiteSpace(name)) Log?.LogWarning("Unknown hotkey '" + name + "', using " + fallback);
            return fallback;
        }

        public void SwitchMemory(string name)
        {
            name = MemoryStore.Safe(name);
            Cfg.MemoryProfile = name;
            Mem = new MemoryStore(DataDir, name);
            Cfg.Save();
            Agent.AddLog("Memory profile: " + name + " (" + Mem.Lessons.Count + " lessons)");
        }

        public bool LoadProfile(string name)
        {
            if (!ProfileStore.Load(DataDir, name, Cfg)) return false;
            ParseKeys();
            SwitchMemory(Cfg.MemoryProfile);
            Cfg.Save();
            Agent.AddLog("Settings profile loaded: " + name);
            return true;
        }

        void Update()
        {
            if (!Gui.CapturingKey)     // while a hotkey is being rebound, the pressed key must not also trigger its old action
            {
                if (Input.GetKeyDown(guiKey)) Gui.Toggle();
                if (!Gui.Typing)
                {
                    if (Input.GetKeyDown(toggleKey)) Agent.Toggle();
                    if (Input.GetKeyDown(pointerKey)) Pointer.Armed = !Pointer.Armed;
                }
                if (Input.GetKeyDown(stopKey)) { Agent.Stop("emergency stop"); Pointer.Armed = false; }
            }

            Gui.UpdateMouseState();
            if (Pointer.Armed && !Gui.MouseOver)
            {
                if (Input.GetMouseButtonDown(0)) Pointer.SetFromMouse();
                else if (Pointer.Mode == 1 && Pointer.Set) Pointer.SetFromMouse();   // live-follow mode: pointer tracks the mouse
                if (Input.GetMouseButtonDown(1)) Pointer.Clear();
            }

            try { Agent.Tick(); }
            catch (Exception e) { Log.LogError(e); }
        }

        /// <summary>Runs after every Update (including the game's PauseHandler, which resets a time scale of 0 back to 1 every frame),
        /// so "pause while thinking" really holds the game still.</summary>
        void LateUpdate()
        {
            if (Agent != null && Agent.HoldingPause) Time.timeScale = 0f;
        }

        void OnGUI()
        {
            if (Gui != null) Gui.Draw();
            Pointer.DrawMarker();
        }

        void OnApplicationQuit()
        {
            Agent?.Stop("game closing");
            Cfg?.Save();
        }
    }

    /// <summary>The spot the human points at for the AI (world coordinates).</summary>
    public static class Pointer
    {
        public static bool Armed;      // pointer tool active (game clicks are suppressed)
        public static bool Set;
        public static int Mode;        // 0 = look here, 1 = follow it (pointer tracks the mouse)
        public static Vector2 World;
        static GameObject go;
        static GUIStyle style, labelStyle, bannerStyle;

        public static Transform Tf
        {
            get
            {
                if (go == null) { go = new GameObject("AIPointer"); go.hideFlags = HideFlags.HideAndDontSave; }
                go.transform.position = new Vector3(World.x, World.y, 0f);
                return go.transform;
            }
        }

        static Camera Cam() { Camera c = Camera.main; if (c == null && Camera.allCamerasCount > 0) c = Camera.allCameras[0]; return c; }

        public static void SetFromMouse()
        {
            Camera cam = Cam();
            if (cam == null) return;
            Vector3 sp = Input.mousePosition;
            sp.z = Mathf.Abs(cam.transform.position.z);
            Vector3 w = cam.ScreenToWorldPoint(sp);
            World = new Vector2(w.x, w.y);
            Set = true;
        }

        public static void Clear() { Set = false; }

        public static void DrawMarker()
        {
            if (!Set && !Armed) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
                bannerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 13, fontStyle = FontStyle.Bold };
            }
            Camera cam = Cam();
            if (cam == null) return;
            if (Set)
            {
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(World.x, World.y, 0f));
                if (sp.z >= 0f)
                {
                    Color old = GUI.color;
                    GUI.color = new Color(1f, 0.9f, 0.1f, 1f);
                    GUI.Label(new Rect(sp.x - 25f, Screen.height - sp.y - 20f, 50f, 40f), "X", style);
                    GUI.Label(new Rect(sp.x - 60f, Screen.height - sp.y + 10f, 120f, 22f), Mode == 1 ? "AI: follow" : "AI: look here", labelStyle);
                    GUI.color = old;
                }
            }
            if (Armed)
            {
                string key = Plugin.Instance != null ? Plugin.Instance.PointerKey.ToString() : "F7";
                GUI.Label(new Rect(Screen.width / 2f - 230f, 8f, 460f, 24f), "POINTER TOOL: left-click = place pointer, right-click = clear (" + key + " = off)", bannerStyle);
            }
        }
    }

    // ---------------------------------------------------------------------------------------------
    //  Harmony patches
    // ---------------------------------------------------------------------------------------------

    /// <summary>After PlayerCamera.Update (which reads the human's input): push the AI's controls into the Body.</summary>
    [HarmonyPatch(typeof(PlayerCamera), "Update")]
    static class Patch_Update
    {
        static void Postfix(PlayerCamera __instance)
        {
            try { if (Plugin.Instance != null && Plugin.Instance.Agent != null) Plugin.Instance.Agent.ApplyControls(__instance); }
            catch (Exception e) { Plugin.Log.LogError(e); }
        }
    }

    /// <summary>Skip the game's keyboard handling while typing in the mod's text boxes or while the AI is in control.
    /// While the AI plays, the human can still pause (Esc), look at the wound view and open the inventory: on those frames the game's
    /// handler runs, and the AI's controls are pushed into the body again right after it (Patch_Update).</summary>
    [HarmonyPatch(typeof(PlayerCamera), "HandleInput")]
    static class Patch_HandleInput
    {
        static readonly string[] PassThrough = { "pause", "woundview", "toggleinventory" };

        static bool Prefix()
        {
            var p = Plugin.Instance;
            if (p == null) return true;
            if (p.Gui != null && (p.Gui.Typing || p.Gui.CapturingKey)) return false;
            if (p.Agent != null && p.Agent.SkipHumanInput)
            {
                if (PauseHandler.paused) return true;     // the pause menu needs the game's own input handling to close
                foreach (string bind in PassThrough)
                {
                    try { if (Input.GetKeyDown(KeyBinds.GetBind(bind))) return true; } catch { }
                }
                return false;
            }
            return true;
        }
    }

    /// <summary>The game's PauseHandler sets a time scale of 0 back to 1 every frame; keep the AI's "pause while thinking" in place.</summary>
    [HarmonyPatch(typeof(PauseHandler), "Update")]
    static class Patch_PauseHandler
    {
        static void Postfix()
        {
            var p = Plugin.Instance;
            if (p != null && p.Agent != null && p.Agent.HoldingPause) Time.timeScale = 0f;
        }
    }

    /// <summary>The game thinks the mouse is over UI while it is over our window or while the pointer tool is on, so clicks don't also hit the world.</summary>
    [HarmonyPatch(typeof(UIUtil), "IsPointerOverUIElement", new Type[0])]
    static class Patch_PointerOverUI
    {
        static void Postfix(ref bool __result)
        {
            var p = Plugin.Instance;
            if (p != null && ((p.Gui != null && p.Gui.MouseOver) || Pointer.Armed)) __result = true;
        }
    }

    [HarmonyPatch(typeof(UIUtil), "IsPointerOverUIElement", new Type[] { typeof(List<RaycastResult>) })]
    static class Patch_PointerOverUIList
    {
        static void Postfix(ref bool __result)
        {
            var p = Plugin.Instance;
            if (p != null && ((p.Gui != null && p.Gui.MouseOver) || Pointer.Armed)) __result = true;
        }
    }

    /// <summary>Captures the game's on-screen alert messages so the AI can read why things fail.</summary>
    [HarmonyPatch(typeof(PlayerCamera), "DoAlert")]
    static class Patch_Alert
    {
        static void Postfix(string text)
        {
            try { if (Plugin.Instance != null && Plugin.Instance.Agent != null) Plugin.Instance.Agent.AddAlert(text); } catch { }
        }
    }

    /// <summary>Hooks that tell the AI WHAT hurt it (traps, creatures, explosions, impacts). A missing method is simply skipped.</summary>
    public static class DamageHooks
    {
        static Body Local() { return PlayerCamera.main != null ? PlayerCamera.main.body : null; }

        static readonly string[][] Hooks =
        {
            new[] { "BearTrap", "OnTriggerEnter2D" },
            new[] { "BarbedFence", "OnTriggerEnter2D" },
            new[] { "CactusScript", "OnCollisionEnter2D" },
            new[] { "CoilScript", "Shock" },
            new[] { "MineScript", "OnCollisionEnter2D" },
            new[] { "SpikeStabberScript", "Stab" },
            new[] { "DamagingCrate", "OnCollisionEnter2D" },
            new[] { "StalactiteDropper", "Drop" },
            new[] { "SpiderHandler", "CheckForLimbDamage" }
        };

        public static void Install(Harmony h)
        {
            int ok = 0;
            Assembly game = typeof(Body).Assembly;
            foreach (var hk in Hooks)
            {
                try
                {
                    Type t = game.GetType(hk[0]);
                    if (t == null) continue;
                    MethodInfo m = AccessTools.Method(t, hk[1]);
                    if (m == null) continue;
                    h.Patch(m, postfix: new HarmonyMethod(typeof(DamageHooks), nameof(HazardPost)));
                    ok++;
                }
                catch (Exception e) { Plugin.Log.LogWarning("hook " + hk[0] + "." + hk[1] + ": " + e.Message); }
            }
            try
            {
                MethodInfo m = AccessTools.Method(typeof(Limb), "ImpactDamage");
                if (m != null) { h.Patch(m, postfix: new HarmonyMethod(typeof(DamageHooks), nameof(ImpactPost))); ok++; }
            }
            catch (Exception e) { Plugin.Log.LogWarning("hook ImpactDamage: " + e.Message); }
            try
            {
                MethodInfo m = AccessTools.Method(typeof(WorldGeneration), "CreateExplosion");
                if (m != null) { h.Patch(m, postfix: new HarmonyMethod(typeof(DamageHooks), nameof(ExplosionPost))); ok++; }
            }
            catch (Exception e) { Plugin.Log.LogWarning("hook CreateExplosion: " + e.Message); }
            Plugin.Log.LogInfo("Damage hooks installed: " + ok);
        }

        public static void HazardPost(object __instance, MethodBase __originalMethod)
        {
            try
            {
                Component c = __instance as Component;
                Body b = Local();
                if (c == null || b == null) return;
                float d = Vector2.Distance(c.transform.position, b.transform.position);
                if (d > 5f) return;
                string tn = c.GetType().Name;
                string label = Senser.HazardInfo.ContainsKey(tn) ? Senser.HazardInfo[tn].Key : tn.Replace("Handler", " creature").Replace("Script", "");
                DamageLog.Note(label + " triggered right next to you (" + d.ToString("0.0") + " blocks away, " + __originalMethod.Name + ")");
            }
            catch { }
        }

        public static void ImpactPost(Limb __instance, float force)
        {
            try
            {
                Body b = Local();
                if (b == null || __instance == null || __instance.body != b || force < 5f) return;
                DamageLog.Note("hard impact / fall on " + __instance.name + " (force " + Mathf.RoundToInt(force) + ")");
            }
            catch { }
        }

        public static void ExplosionPost(ExplosionParams param)
        {
            try
            {
                Body b = Local();
                if (b == null || param == null) return;
                float d = Vector2.Distance(param.position, b.transform.position);
                if (d < 14f) DamageLog.Note("an explosion " + d.ToString("0.0") + " blocks away");
            }
            catch { }
        }
    }
}
