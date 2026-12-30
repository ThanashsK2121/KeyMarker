#pragma warning disable CS8618
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using BepInEx.Unity.IL2CPP.Configuration;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using AnchorDict = System.Collections.Generic.Dictionary<int, UnityEngine.Transform>;
using BoolDict = System.Collections.Generic.Dictionary<int, bool>;
using BoolResult = Comfort.Common.Result<bool>;
using DoorList = System.Collections.Generic.List<EFT.Interactive.WorldInteractiveObject>;
using GameWorldSingleton = Comfort.Common.Singleton<EFT.GameWorld>;
using KeyDict = System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<KeyMarker.KeyLocationData>>;
using MarkedDict = System.Collections.Generic.Dictionary<string, string>;
using RaycastList = Il2CppSystem.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>;
using RectList = System.Collections.Generic.List<UnityEngine.Rect>;
using SysList = System.Collections.Generic.List<KeyMarker.KeyLocationData>;
using VisibleDict = System.Collections.Generic.Dictionary<int, bool>;

namespace KeyMarker
{
    [BepInPlugin("com.custom.keymarker", "Key Marker", "1.0.1")]
    public class KeyMarkerPlugin : BasePlugin
    {
        public static ManualLogSource Logger;

        // 1. General
        public static ConfigEntry<bool> ModEnabled;
        public static ConfigEntry<bool> AutoMarkCarriedKeys;
        public static ConfigEntry<bool> AutoClearOnUnlock;
        public static ConfigEntry<KeyboardShortcut> QuickClearKey;
        public static ConfigEntry<KeyboardShortcut> ToggleHudKey;

        // 2. Appearance
        public static ConfigEntry<bool> ShowLockTypeIcon;
        public static ConfigEntry<int> IconPixelSize;
        public static ConfigEntry<Color> MarkerColor;
        public static ConfigEntry<Color> KeycardColor;
        public static ConfigEntry<Color> SafeColor;
        public static ConfigEntry<Color> DistanceColor;
        public static ConfigEntry<int> FontSize;
        public static ConfigEntry<bool> TextOutline;
        public static ConfigEntry<bool> ShowBackground;
        public static ConfigEntry<float> BackgroundOpacity;
        public static ConfigEntry<float> VerticalOffset;
        public static ConfigEntry<float> LowObjectExtraHeight;

        // 3. Behavior & Distance
        public static ConfigEntry<float> MinMarkerDistance;
        public static ConfigEntry<float> MaxMarkerDistance;
        public static ConfigEntry<bool> DynamicScaling;
        public static ConfigEntry<bool> PreventOverlapStacking;
        public static ConfigEntry<bool> ShowKeyName;
        public static ConfigEntry<bool> ShowDistance;
        public static ConfigEntry<bool> ShowFloorArrows;
        public static ConfigEntry<float> FloorHeightThreshold;
        public static ConfigEntry<bool> ShowOffscreenArrows;
        public static ConfigEntry<float> OffscreenEdgeMargin;
        public static ConfigEntry<bool> NameOnlyWhenLooking;
        public static ConfigEntry<bool> RequireAdsForName;
        public static ConfigEntry<float> LookRadiusPixels;
        public static ConfigEntry<bool> FadeBehindWalls;
        public static ConfigEntry<float> OccludedOpacity;

        public override void Load()
        {
            Logger = Log;

            // 1. General
            ModEnabled = Config.Bind("1. General", "Enable Mod", true, "Enable or disable Key Marker");
            AutoMarkCarriedKeys = Config.Bind("1. General", "Auto-Mark Carried Keys", false, "Automatically mark doors for all keys in your inventory / secure container / keycases");
            AutoClearOnUnlock = Config.Bind("1. General", "Clear Mark On Unlock", true, "Automatically remove the marker when the door is unlocked");
            QuickClearKey = Config.Bind("1. General", "Quick Unmark All Shortcut", KeyboardShortcut.Empty, "Hotkey to clear all active door markers");
            ToggleHudKey = Config.Bind("1. General", "Toggle HUD Visibility Shortcut", KeyboardShortcut.Empty, "Hotkey to temporarily hide or show markers on screen without deleting them");

            // 2. Appearance
            ShowLockTypeIcon = Config.Bind("2. Appearance", "Show 2D Lock Icons (Key / Card / Safe)", true, "Render custom 2D icons and colors for mechanical keys, keycards, and safes");
            IconPixelSize = Config.Bind("2. Appearance", "Icon Size (Pixels)", 16, new ConfigDescription("Size of the 2D icons in pixels", new AcceptableValueRange<int>(12, 28)));
            MarkerColor = Config.Bind("2. Appearance", "Key Marker Color", new Color(1f, 0.84f, 0.2f, 1f), "Main color for mechanical keys");
            KeycardColor = Config.Bind("2. Appearance", "Keycard Marker Color", new Color(0.25f, 0.88f, 1f, 1f), "Main color for electronic keycards");
            SafeColor = Config.Bind("2. Appearance", "Safe Marker Color", new Color(0.3f, 0.95f, 0.55f, 1f), "Main color for safes and locked containers");
            DistanceColor = Config.Bind("2. Appearance", "Distance Text Color", new Color(0.85f, 0.9f, 0.95f, 1f), "Color of the distance indicator");
            FontSize = Config.Bind("2. Appearance", "Font Size", 14, new ConfigDescription("Base text size of the marker", new AcceptableValueRange<int>(10, 26)));
            TextOutline = Config.Bind("2. Appearance", "Text Shadow Outline", true, "Render a dark shadow behind text (great when background is off)");
            ShowBackground = Config.Bind("2. Appearance", "Show Dark Background", true, "Draw a subtle dark badge behind the text");
            BackgroundOpacity = Config.Bind("2. Appearance", "Background Opacity", 0.55f, new ConfigDescription("Transparency of the dark background badge", new AcceptableValueRange<float>(0f, 1f)));
            VerticalOffset = Config.Bind("2. Appearance", "Vertical Offset (Meters)", 0.0f, new ConfigDescription("Adjust marker height on all doors (-1.5m to +2.0m)", new AcceptableValueRange<float>(-1.5f, 2.0f)));
            LowObjectExtraHeight = Config.Bind("2. Appearance", "Car Trunk / Safe Height Boost", 0.55f, new ConfigDescription("Extra height boost for low objects like car trunks, safes, and cash registers", new AcceptableValueRange<float>(0f, 1.5f)));
            // 3. Behavior & Distance
            MinMarkerDistance = Config.Bind("3. Behavior & Distance", "Hide Closer Than (Meters)", 1.5f, new ConfigDescription("Hide marker when standing right next to the door", new AcceptableValueRange<float>(0f, 15f)));
            MaxMarkerDistance = Config.Bind("3. Behavior & Distance", "Max Distance (Meters)", 500f, new ConfigDescription("Hide marker beyond this distance", new AcceptableValueRange<float>(20f, 1500f)));
            DynamicScaling = Config.Bind("3. Behavior & Distance", "Dynamic Distance Scaling", true, "Slightly shrink text size when far away from the door");
            PreventOverlapStacking = Config.Bind("3. Behavior & Distance", "Prevent Overlapping Labels", true, "Automatically stack nearby markers vertically so text does not overlap");
            ShowKeyName = Config.Bind("3. Behavior & Distance", "Show Key Name", true, "Display the name of the marked key");
            ShowDistance = Config.Bind("3. Behavior & Distance", "Show Distance", true, "Display distance in meters to the door");
            ShowFloorArrows = Config.Bind("3. Behavior & Distance", "Show Floor Indicator (▲/▼)", true, "Show an up/down arrow next to distance when the door is on a higher or lower floor");
            FloorHeightThreshold = Config.Bind("3. Behavior & Distance", "Floor Height Threshold (Meters)", 2.5f, new ConfigDescription("Height difference required to show ▲ or ▼", new AcceptableValueRange<float>(1.0f, 8.0f)));
            ShowOffscreenArrows = Config.Bind("3. Behavior & Distance", "Show Off-Screen Edge Arrows", true, "Show directional arrows at the edge of the screen when a marked door is behind or beside you");
            OffscreenEdgeMargin = Config.Bind("3. Behavior & Distance", "Screen Edge Padding (Pixels)", 45f, new ConfigDescription("Distance from screen edges for off-screen directional arrows", new AcceptableValueRange<float>(20f, 150f)));
            NameOnlyWhenLooking = Config.Bind("3. Behavior & Distance", "Compact Mode (Name On Look)", false, "Show only icon & distance until you look near the marker");
            RequireAdsForName = Config.Bind("3. Behavior & Distance", "Require ADS (Right Click) For Name", false, "When Compact Mode is on, also require aiming down sights (ADS) to show the key name");
            LookRadiusPixels = Config.Bind("3. Behavior & Distance", "Look Detection Radius (Pixels)", 90f, new ConfigDescription("How close to the center of your screen the marker must be to reveal its name", new AcceptableValueRange<float>(20f, 300f)));
            FadeBehindWalls = Config.Bind("3. Behavior & Distance", "Fade Behind Walls", true, "Dim marker opacity when the door is obstructed by walls or terrain");
            OccludedOpacity = Config.Bind("3. Behavior & Distance", "Occluded Opacity", 0.35f, new ConfigDescription("Opacity multiplier when behind walls (0.1 to 1.0)", new AcceptableValueRange<float>(0.1f, 1.0f)));

            KeyDatabase.Load();

            ClassInjector.RegisterTypeInIl2Cpp<KeyMarkerRunner>();
            AddComponent<KeyMarkerRunner>();

            Logger.LogInfo("Key Marker 1.0.1 loaded!");
        }
    }

    public class KeyLocationData
    {
        public string KeyTemplateId;
        public string MapId;
        public float X;
        public float Y;
        public float Z;
    }

    public static class KeyDatabase
    {
        private static readonly string DbPath = Path.Combine(BepInEx.Paths.ConfigPath, "KeyMarker_Locations.txt");
        private static readonly KeyDict _entries = new(StringComparer.OrdinalIgnoreCase);
        private static readonly MarkedDict _markedKeys = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _knownKeycards = new(StringComparer.OrdinalIgnoreCase);
        private static float _lastToggleTime = -10f;

        public static bool HasAnyMarks => _markedKeys.Count > 0;

        public static bool IsMarked(string keyTemplateId)
        {
            return !string.IsNullOrEmpty(keyTemplateId) && _markedKeys.ContainsKey(keyTemplateId);
        }

        public static bool IsKeycard(string keyTemplateId)
        {
            return !string.IsNullOrEmpty(keyTemplateId) && _knownKeycards.Contains(keyTemplateId);
        }

        public static void RegisterKeyType(string keyTemplateId, bool isKeycard)
        {
            if (string.IsNullOrEmpty(keyTemplateId)) return;
            if (isKeycard)
                _knownKeycards.Add(keyTemplateId);
        }

        public static string GetMarkedName(string keyTemplateId)
        {
            if (!string.IsNullOrEmpty(keyTemplateId) && _markedKeys.TryGetValue(keyTemplateId, out string name))
                return name;
            return string.Empty;
        }

        public static void ToggleMark(string keyTemplateId, string keyName, bool isKeycard = false)
        {
            if (string.IsNullOrEmpty(keyTemplateId)) return;
            if (Time.unscaledTime - _lastToggleTime < 0.25f)
                return;
            _lastToggleTime = Time.unscaledTime;

            RegisterKeyType(keyTemplateId, isKeycard);

            if (_markedKeys.ContainsKey(keyTemplateId))
            {
                _markedKeys.Remove(keyTemplateId);
                KeyMarkerPlugin.Logger.LogInfo($"Unmarked: {keyName}");
                return;
            }

            _markedKeys[keyTemplateId] = keyName;
            string mapInfo = GetMapsText(keyTemplateId);
            KeyMarkerPlugin.Logger.LogInfo($"Marked: {keyName} ({mapInfo})");
        }

        public static void SetAutoMarks(MarkedDict newMarks)
        {
            _markedKeys.Clear();
            foreach (var kv in newMarks)
            {
                _markedKeys[kv.Key] = kv.Value;
            }
        }

        public static void RemoveMark(string keyTemplateId)
        {
            if (!string.IsNullOrEmpty(keyTemplateId))
                _markedKeys.Remove(keyTemplateId);
        }

        public static void ClearAllMarks()
        {
            _markedKeys.Clear();
        }
        public static string GetMapsText(string keyTemplateId)
        {
            if (!_entries.TryGetValue(keyTemplateId, out var list) || list.Count == 0)
                return "Enter raid to locate door";

            var maps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
                maps.Add(FormatMapName(list[i].MapId));

            return string.Join(", ", maps);
        }

        public static void RecordDoor(string keyTemplateId, string mapId, Vector3 pos)
        {
            if (string.IsNullOrEmpty(keyTemplateId) || string.IsNullOrEmpty(mapId)) return;

            if (!_entries.TryGetValue(keyTemplateId, out var list))
            {
                list = new SysList();
                _entries[keyTemplateId] = list;
            }

            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                if (string.Equals(item.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                {
                    float dx = item.X - pos.x;
                    float dy = item.Y - pos.y;
                    float dz = item.Z - pos.z;
                    if (dx * dx + dy * dy + dz * dz < 4f)
                        return;
                }
            }

            list.Add(new KeyLocationData
            {
                KeyTemplateId = keyTemplateId,
                MapId = mapId,
                X = pos.x,
                Y = pos.y,
                Z = pos.z
            });

            Save();
        }

        public static void Save()
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var kv in _entries)
                {
                    for (int i = 0; i < kv.Value.Count; i++)
                    {
                        var d = kv.Value[i];
                        sb.AppendLine($"{d.KeyTemplateId}|{d.MapId}|{d.X:F2}|{d.Y:F2}|{d.Z:F2}");
                    }
                }
                File.WriteAllText(DbPath, sb.ToString());
            }
            catch (Exception ex)
            {
                KeyMarkerPlugin.Logger.LogWarning($"Failed to save key DB: {ex.Message}");
            }
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(DbPath)) return;
                _entries.Clear();
                var lines = File.ReadAllLines(DbPath);
                for (int i = 0; i < lines.Length; i++)
                {
                    var parts = lines[i].Split('|');
                    if (parts.Length < 5) continue;
                    if (float.TryParse(parts[2], out float x) &&
                        float.TryParse(parts[3], out float y) &&
                        float.TryParse(parts[4], out float z))
                    {
                        if (!_entries.TryGetValue(parts[0], out var list))
                        {
                            list = new SysList();
                            _entries[parts[0]] = list;
                        }
                        list.Add(new KeyLocationData
                        {
                            KeyTemplateId = parts[0],
                            MapId = parts[1],
                            X = x,
                            Y = y,
                            Z = z
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                KeyMarkerPlugin.Logger.LogWarning($"Failed to load key DB: {ex.Message}");
            }
        }

        private static string FormatMapName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Unknown";
            string lower = raw.ToLowerInvariant();
            if (lower.Contains("bigmap")) return "Customs";
            if (lower.Contains("woods")) return "Woods";
            if (lower.Contains("shoreline")) return "Shoreline";
            if (lower.Contains("interchange")) return "Interchange";
            if (lower.Contains("rezerv")) return "Reserve";
            if (lower.Contains("laboratory")) return "Labs";
            if (lower.Contains("lighthouse")) return "Lighthouse";
            if (lower.Contains("tarkovstreets")) return "Streets of Tarkov";
            if (lower.Contains("sandbox")) return "Ground Zero";
            if (lower.Contains("factory")) return "Factory";
            return raw;
        }
    }
    public class KeyMarkerRunner : MonoBehaviour
    {
        public KeyMarkerRunner(IntPtr ptr) : base(ptr) { }

        private readonly DoorList _raidDoors = new();
        private readonly AnchorDict _doorAnchors = new();
        private readonly VisibleDict _doorVisible = new();
        private readonly BoolDict _doorIsLowObject = new();
        private readonly BoolDict _doorIsKeycard = new();
        private readonly BoolDict _doorIsSafe = new();
        private readonly RectList _drawnRects = new();

        private Camera _cam;
        private GUIStyle _labelStyle;
        private GUIStyle _shadowStyle;
        private GUIStyle _bgStyle;
        private Texture2D _bgTexVisible;
        private Texture2D _bgTexOccluded;
        private float _lastBgOpacity = -1f;
        private float _lastOccOpacity = -1f;
        private string _currentMapId = string.Empty;
        private bool _hudVisible = true;

        private bool _lastRightClickWasKey = false;
        private bool _rightClickedIsKeycard = false;
        private string _rightClickedKeyId = string.Empty;
        private string _rightClickedKeyName = string.Empty;
        private float _rightClickTime = 0f;
        private SimpleContextMenuButton _injectedButton;
        private SimpleContextMenuButton _lastTemplateBtn;
        private SimpleContextMenu _cachedContextMenu;
        private readonly PointerEventData _reusablePointerData = new PointerEventData(null);
        private readonly RaycastList _reusableRaycastResults = new RaycastList();
        private Sprite _markIcon;

        private Texture2D _texKeyIcon;
        private Texture2D _texCardIcon;
        private Texture2D _texSafeIcon;

        private void Start()
        {
            BuildMarkIcon();
            BuildLockTypeTextures();
            StartCoroutine(ScanRaidDoorsLoop().WrapToIl2Cpp());
            StartCoroutine(AutoMarkAndVisibilityLoop().WrapToIl2Cpp());
        }

        private static bool IsInRaid()
        {
            return GameWorldSingleton.Instantiated &&
                   GameWorldSingleton.Instance != null &&
                   GameWorldSingleton.Instance.MainPlayer != null;
        }

        private static bool CheckItemIsKeycard(Item item)
        {
            if (item == null) return false;
            if (item.TryGetItemComponent<KeycardComponent>(out _))
                return true;

            string name = item.LocalizedName() ?? string.Empty;
            return name.IndexOf("keycard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("card", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void BuildMarkIcon()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };

            float half = size * 0.5f;
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Mathf.Abs(x - half) + Mathf.Abs(y - half);
                    if ((dist <= 8.5f && dist >= 5.0f) || dist <= 2.5f)
                        pixels[y * size + x] = new Color(1f, 0.85f, 0.2f, 1f);
                    else
                        pixels[y * size + x] = Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            _markIcon = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private void BuildLockTypeTextures()
        {
            _texKeyIcon = CreateKeyTexture(24);
            _texCardIcon = CreateCardTexture(24);
            _texSafeIcon = CreateSafeTexture(24);
        }

        private static Texture2D CreateKeyTexture(int s)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color[s * s];
            Color w = Color.white;

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - 6.5f;
                    float dy = y - 12f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool ring = r <= 5.2f && r >= 2.3f;
                    bool shaft = x >= 10 && x <= 21 && y >= 11 && y <= 13;
                    bool tooth1 = x >= 16 && x <= 17 && y >= 7 && y <= 11;
                    bool tooth2 = x >= 19 && x <= 21 && y >= 6 && y <= 11;

                    px[y * s + x] = (ring || shaft || tooth1 || tooth2) ? w : Color.clear;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
        private static Texture2D CreateCardTexture(int s)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color[s * s];
            Color w = Color.white;
            Color dim = new Color(1f, 1f, 1f, 0.35f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool inside = x >= 2 && x <= 21 && y >= 5 && y <= 18;
                    if (!inside)
                    {
                        px[y * s + x] = Color.clear;
                        continue;
                    }

                    bool border = x == 2 || x == 21 || y == 5 || y == 18;
                    bool stripe = y >= 14 && y <= 16;
                    bool chip = x >= 5 && x <= 8 && y >= 8 && y <= 11;

                    if (border || stripe || chip)
                        px[y * s + x] = w;
                    else
                        px[y * s + x] = dim;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateSafeTexture(int s)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color[s * s];
            Color w = Color.white;
            Color dim = new Color(1f, 1f, 1f, 0.3f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool body = x >= 4 && x <= 19 && y >= 4 && y <= 20;
                    bool feet = (x >= 5 && x <= 7 && y >= 2 && y <= 3) || (x >= 16 && x <= 18 && y >= 2 && y <= 3);

                    if (!body && !feet)
                    {
                        px[y * s + x] = Color.clear;
                        continue;
                    }

                    if (feet)
                    {
                        px[y * s + x] = w;
                        continue;
                    }

                    bool outerBorder = x == 4 || x == 19 || y == 4 || y == 20;
                    bool innerDoor = (x == 6 || x == 17) && y >= 6 && y <= 18 || (y == 6 || y == 18) && x >= 6 && x <= 17;

                    float dx = x - 12.5f;
                    float dy = y - 12f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool dial = r <= 3.2f && r >= 1.3f;
                    bool handle = x == 8 && y >= 10 && y <= 14;

                    if (outerBorder || innerDoor || dial || handle)
                        px[y * s + x] = w;
                    else
                        px[y * s + x] = dim;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private void Update()
        {
            if (!KeyMarkerPlugin.ModEnabled.Value) return;

            if (KeyMarkerPlugin.ToggleHudKey.Value.IsDown())
            {
                _hudVisible = !_hudVisible;
            }

            if (KeyDatabase.HasAnyMarks && KeyMarkerPlugin.QuickClearKey.Value.IsDown())
            {
                KeyDatabase.ClearAllMarks();
            }

            if (!IsInRaid())
            {
                if (_injectedButton != null && _injectedButton.gameObject.activeSelf)
                    _injectedButton.gameObject.SetActive(false);
                return;
            }

            if (!Cursor.visible)
            {
                _rightClickTime = 0f;
                return;
            }

            if (Input.GetMouseButtonDown(1))
            {
                DetectRightClickedKey();
            }

            if (Time.unscaledTime - _rightClickTime < 0.4f)
            {
                SyncContextButtonState();
            }
        }
        private void DetectRightClickedKey()
        {
            _lastRightClickWasKey = false;
            _rightClickedIsKeycard = false;
            _rightClickedKeyId = string.Empty;
            _rightClickedKeyName = string.Empty;

            var es = EventSystem.current;
            if (es == null) return;

            _reusablePointerData.Reset();
            _reusablePointerData.position = Input.mousePosition;
            _reusableRaycastResults.Clear();

            es.RaycastAll(_reusablePointerData, _reusableRaycastResults);

            for (int i = 0; i < _reusableRaycastResults.Count; i++)
            {
                var go = _reusableRaycastResults[i].gameObject;
                if (go == null) continue;

                // Σταματάμε αμέσως μόλις βρούμε το 1ο ItemView (το πιο μπροστινό UI στοιχείο)
                var itemView = go.GetComponentInParent<ItemView>();
                if (itemView != null)
                {
                    Item item = itemView.Item;
                    if (item != null && item.TryGetItemComponent<KeyComponent>(out _))
                    {
                        _lastRightClickWasKey = true;
                        _rightClickedIsKeycard = CheckItemIsKeycard(item);
                        _rightClickedKeyId = item.TemplateId;
                        _rightClickedKeyName = item.LocalizedName();
                        _rightClickTime = Time.unscaledTime;
                        KeyDatabase.RegisterKeyType(_rightClickedKeyId, _rightClickedIsKeycard);
                    }
                    else
                    {
                        // Δεν είναι κλειδί -> κρύψε αμέσως το κουμπί χωρίς FindObjectOfType
                        if (_injectedButton != null && _injectedButton.gameObject.activeSelf)
                            _injectedButton.gameObject.SetActive(false);
                        _rightClickTime = 0f;
                    }
                    return;
                }
            }

            if (_injectedButton != null && _injectedButton.gameObject.activeSelf)
                _injectedButton.gameObject.SetActive(false);
            _rightClickTime = 0f;
        }

        private void SyncContextButtonState()
        {
            if (!IsInRaid() || !Cursor.visible || !_lastRightClickWasKey || string.IsNullOrEmpty(_rightClickedKeyId))
            {
                _rightClickTime = 0f;
                return;
            }

            if (_cachedContextMenu == null)
            {
                _cachedContextMenu = UnityEngine.Object.FindObjectOfType<SimpleContextMenu>(true);
            }

            if (_cachedContextMenu == null || !_cachedContextMenu.gameObject.activeInHierarchy)
                return;

            var menu = _cachedContextMenu;
            var existingBtns = menu.GetComponentsInChildren<SimpleContextMenuButton>(true);
            if (existingBtns == null || existingBtns.Length == 0) return;

            SimpleContextMenuButton templateBtn = null;
            for (int i = 0; i < existingBtns.Length; i++)
            {
                var btn = existingBtns[i];
                if (btn.gameObject.activeInHierarchy && !btn.Blocked && !btn._locked &&
                    !btn.name.Contains("Discard", StringComparison.OrdinalIgnoreCase) &&
                    !btn.name.Contains("KeyMarker", StringComparison.OrdinalIgnoreCase))
                {
                    templateBtn = btn;
                    break;
                }
            }

            if (templateBtn == null)
                templateBtn = existingBtns[0];

            _lastTemplateBtn = templateBtn;

            if (_injectedButton == null)
            {
                var cloneObj = UnityEngine.Object.Instantiate(templateBtn.gameObject, templateBtn.transform.parent);
                cloneObj.name = "KeyMarker_MarkButton";
                _injectedButton = cloneObj.GetComponent<SimpleContextMenuButton>();
            }

            if (_injectedButton != null)
            {
                _injectedButton.gameObject.SetActive(true);

                int targetIdx = templateBtn.transform.GetSiblingIndex();
                if (_injectedButton.transform.GetSiblingIndex() > targetIdx)
                    _injectedButton.transform.SetSiblingIndex(targetIdx);

                string capturedId = _rightClickedKeyId;
                string capturedName = _rightClickedKeyName;
                bool capturedIsCard = _rightClickedIsKeycard;
                bool isAlreadyMarked = KeyDatabase.IsMarked(capturedId);
                string caption = isAlreadyMarked ? "UNMARK DOOR" : "MARK DOOR";

                Action onClick = () =>
                {
                    KeyDatabase.ToggleMark(capturedId, capturedName, capturedIsCard);
                    menu.Close();
                };

                var il2cppAction = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(onClick);

                _injectedButton.Blocked = false;
                _injectedButton._locked = false;

                _injectedButton.Show(
                    caption,
                    string.Empty,
                    _markIcon,
                    il2cppAction,
                    null,
                    false,
                    false
                );

                UnlockInjectedButton();
                StartCoroutine(UnlockButtonSequence().WrapToIl2Cpp());
            }

            _rightClickTime = 0f;
        }


        private IEnumerator UnlockButtonSequence()
        {
            UnlockInjectedButton();
            yield return null;
            UnlockInjectedButton();
            yield return new WaitForEndOfFrame();
            UnlockInjectedButton();
        }

        private void UnlockInjectedButton()
        {
            if (_injectedButton == null || !_injectedButton.gameObject.activeInHierarchy) return;

            _injectedButton.enabled = true;
            _injectedButton.Blocked = false;
            _injectedButton._locked = false;
            _injectedButton.SetButtonInteraction(new BoolResult(true).Cast<Comfort.Common.IResult>());

            if (_lastTemplateBtn != null)
            {
                int targetIdx = _lastTemplateBtn.transform.GetSiblingIndex();
                if (_injectedButton.transform.GetSiblingIndex() > targetIdx)
                    _injectedButton.transform.SetSiblingIndex(targetIdx);

                var srcGraphics = _lastTemplateBtn.GetComponentsInChildren<Graphic>(true);
                var dstGraphics = _injectedButton.GetComponentsInChildren<Graphic>(true);
                int count = Mathf.Min(srcGraphics.Length, dstGraphics.Length);
                for (int i = 0; i < count; i++)
                {
                    if (srcGraphics[i] != null && dstGraphics[i] != null)
                    {
                        if (dstGraphics[i] is Image img && img.sprite == _markIcon) continue;
                        dstGraphics[i].color = srcGraphics[i].color;
                    }
                }
            }

            var transforms = _injectedButton.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                string tName = transforms[i].name;
                if (tName.Contains("Lock", StringComparison.OrdinalIgnoreCase) ||
                    tName.Contains("Block", StringComparison.OrdinalIgnoreCase) ||
                    tName.Contains("Disable", StringComparison.OrdinalIgnoreCase))
                {
                    transforms[i].gameObject.SetActive(false);
                }
            }
        }

        private Transform CreateDoorAnchor(WorldInteractiveObject door)
        {
            int id = door.GetInstanceID();
            var renderers = door.GetComponentsInChildren<MeshRenderer>(true);
            Bounds combined = new Bounds();
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r.bounds.size.sqrMagnitude < 0.001f) continue;

                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }

            bool isLowObj = false;
            string objName = door.name ?? string.Empty;
            if (objName.IndexOf("trunk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                objName.IndexOf("baggage", StringComparison.OrdinalIgnoreCase) >= 0 ||
                objName.IndexOf("safe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                objName.IndexOf("cash", StringComparison.OrdinalIgnoreCase) >= 0 ||
                objName.IndexOf("register", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (hasBounds && combined.size.y < 1.35f))
            {
                isLowObj = true;
            }
            _doorIsLowObject[id] = isLowObj;

            string keyNameLower = KeyDatabase.GetMarkedName(door.KeyId);
            bool isSafe = objName.IndexOf("safe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          keyNameLower.IndexOf("safe", StringComparison.OrdinalIgnoreCase) >= 0;
            _doorIsSafe[id] = isSafe;

            bool isCardDoor = door.TryCast<KeycardDoor>() != null ||
                              objName.IndexOf("keycard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              objName.IndexOf("card", StringComparison.OrdinalIgnoreCase) >= 0;
            _doorIsKeycard[id] = isCardDoor;
            if (isCardDoor && !string.IsNullOrEmpty(door.KeyId))
            {
                KeyDatabase.RegisterKeyType(door.KeyId, true);
            }

            Vector3 worldCenter = hasBounds
                ? combined.center
                : door.transform.position + Vector3.up * 0.9f;

            var anchorObj = new GameObject("KeyMarker_Anchor");
            anchorObj.transform.SetParent(door.transform, true);
            anchorObj.transform.position = worldCenter;
            return anchorObj.transform;
        }

        private IEnumerator ScanRaidDoorsLoop()
        {
            var wait = new WaitForSeconds(0.5f);
            while (true)
            {
                if (!KeyMarkerPlugin.ModEnabled.Value)
                {
                    yield return wait;
                    continue;
                }

                if (IsInRaid())
                {
                    var gw = GameWorldSingleton.Instance;
                    string mapId = gw.LocationId ?? "Unknown";
                    if (_raidDoors.Count == 0 || _currentMapId != mapId)
                    {
                        _currentMapId = mapId;
                        _raidDoors.Clear();
                        _doorAnchors.Clear();
                        _doorVisible.Clear();
                        _doorIsLowObject.Clear();
                        _doorIsKeycard.Clear();
                        _doorIsSafe.Clear();

                        var allInteractives = UnityEngine.Object.FindObjectsByType<WorldInteractiveObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                        for (int i = 0; i < allInteractives.Length; i++)
                        {
                            var wio = allInteractives[i];
                            if (wio != null && !string.IsNullOrEmpty(wio.KeyId))
                            {
                                _raidDoors.Add(wio);
                                Transform anchor = CreateDoorAnchor(wio);
                                _doorAnchors[wio.GetInstanceID()] = anchor;
                                _doorVisible[wio.GetInstanceID()] = true;
                                KeyDatabase.RecordDoor(wio.KeyId, mapId, anchor.position);
                            }
                        }
                    }
                }
                else if (_raidDoors.Count > 0)
                {
                    _raidDoors.Clear();
                    _doorAnchors.Clear();
                    _doorVisible.Clear();
                    _doorIsLowObject.Clear();
                    _doorIsKeycard.Clear();
                    _doorIsSafe.Clear();
                    _currentMapId = string.Empty;
                }

                yield return wait;
            }
        }

        private IEnumerator AutoMarkAndVisibilityLoop()
        {
            var wait = new WaitForSeconds(0.25f);
            int tick = 0;

            while (true)
            {
                yield return wait;
                if (!KeyMarkerPlugin.ModEnabled.Value || !IsInRaid()) continue;

                tick++;

                if (KeyMarkerPlugin.AutoMarkCarriedKeys.Value && tick % 6 == 0)
                {
                    ScanPlayerCarriedKeys();
                }

                if (KeyMarkerPlugin.FadeBehindWalls.Value && KeyDatabase.HasAnyMarks && _raidDoors.Count > 0)
                {
                    Camera cam = GetActiveCamera();
                    if (cam != null)
                    {
                        Vector3 camPos = cam.transform.position;
                        float vOffset = KeyMarkerPlugin.VerticalOffset.Value;
                        float lowBoost = KeyMarkerPlugin.LowObjectExtraHeight.Value;
                        float maxDist = KeyMarkerPlugin.MaxMarkerDistance.Value;

                        for (int i = 0; i < _raidDoors.Count; i++)
                        {
                            var door = _raidDoors[i];
                            if (door == null || !KeyDatabase.IsMarked(door.KeyId)) continue;

                            int id = door.GetInstanceID();
                            if (!_doorAnchors.TryGetValue(id, out Transform anchor) || anchor == null) continue;

                            float extraY = (_doorIsLowObject.TryGetValue(id, out bool isLow) && isLow) ? lowBoost : 0f;
                            Vector3 targetPos = anchor.position + Vector3.up * (vOffset + extraY);
                            Vector3 dir = targetPos - camPos;
                            float dist = dir.magnitude;

                            if (dist > maxDist || dist < 0.2f)
                            {
                                _doorVisible[id] = true;
                                continue;
                            }

                            bool isObstructed = Physics.Raycast(camPos, dir / dist, out RaycastHit hit, dist - 0.35f, ~0, QueryTriggerInteraction.Ignore);
                            if (isObstructed && hit.transform != null)
                            {
                                isObstructed = !hit.transform.IsChildOf(door.transform) && hit.transform != door.transform;
                            }

                            _doorVisible[id] = !isObstructed;
                        }
                    }
                }
            }
        }

        private void ScanPlayerCarriedKeys()
        {
            try
            {
                var player = GameWorldSingleton.Instance?.MainPlayer;
                var equipment = player?.InventoryController?.Inventory?.Equipment;
                if (equipment == null) return;

                var foundKeys = new MarkedDict(StringComparer.OrdinalIgnoreCase);
                var allItems = equipment.GetAllItems();

                foreach (var item in allItems)
                {
                    if (item != null && item.TryGetItemComponent<KeyComponent>(out _))
                    {
                        KeyDatabase.RegisterKeyType(item.TemplateId, CheckItemIsKeycard(item));
                        foundKeys[item.TemplateId] = item.LocalizedName();
                    }
                }

                KeyDatabase.SetAutoMarks(foundKeys);
            }
            catch { }
        }

        private Camera GetActiveCamera()
        {
            if (_cam != null && _cam.isActiveAndEnabled && _cam.gameObject.activeInHierarchy)
                return _cam;

            _cam = Camera.main;
            return _cam;
        }
        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!KeyMarkerPlugin.ModEnabled.Value) return;
            if (!_hudVisible) return;
            if (!KeyDatabase.HasAnyMarks) return;
            if (_raidDoors.Count == 0) return;

            EnsureStyles();

            Camera cam = GetActiveCamera();
            if (cam == null) return;

            float minDist = KeyMarkerPlugin.MinMarkerDistance.Value;
            float maxDist = KeyMarkerPlugin.MaxMarkerDistance.Value;
            float vOffset = KeyMarkerPlugin.VerticalOffset.Value;
            float lowBoost = KeyMarkerPlugin.LowObjectExtraHeight.Value;

            bool showLockIcons = KeyMarkerPlugin.ShowLockTypeIcon.Value;
            int iconPx = KeyMarkerPlugin.IconPixelSize.Value;

            Color baseKeyCol = KeyMarkerPlugin.MarkerColor.Value;
            Color baseCardCol = KeyMarkerPlugin.KeycardColor.Value;
            Color baseSafeCol = KeyMarkerPlugin.SafeColor.Value;
            Color baseDistCol = KeyMarkerPlugin.DistanceColor.Value;

            int baseFont = KeyMarkerPlugin.FontSize.Value;
            bool dynScale = KeyMarkerPlugin.DynamicScaling.Value;
            bool preventOverlap = KeyMarkerPlugin.PreventOverlapStacking.Value;
            bool showBg = KeyMarkerPlugin.ShowBackground.Value;
            bool showOutline = KeyMarkerPlugin.TextOutline.Value;
            bool showName = KeyMarkerPlugin.ShowKeyName.Value;
            bool showDist = KeyMarkerPlugin.ShowDistance.Value;
            bool showFloorArrows = KeyMarkerPlugin.ShowFloorArrows.Value;
            float floorThresh = KeyMarkerPlugin.FloorHeightThreshold.Value;
            bool showOffscreen = KeyMarkerPlugin.ShowOffscreenArrows.Value;
            float edgeMargin = KeyMarkerPlugin.OffscreenEdgeMargin.Value;
            bool compactMode = KeyMarkerPlugin.NameOnlyWhenLooking.Value;
            bool requireAds = KeyMarkerPlugin.RequireAdsForName.Value;
            float lookRadius = KeyMarkerPlugin.LookRadiusPixels.Value;
            bool fadeWalls = KeyMarkerPlugin.FadeBehindWalls.Value;
            float occMult = KeyMarkerPlugin.OccludedOpacity.Value;

            bool isAimingDownSights = Input.GetMouseButton(1);

            float camW = cam.pixelWidth > 0 ? cam.pixelWidth : Screen.width;
            float camH = cam.pixelHeight > 0 ? cam.pixelHeight : Screen.height;
            float screenW = Screen.width;
            float screenH = Screen.height;
            Vector2 screenCenter = new Vector2(screenW * 0.5f, screenH * 0.5f);

            float playerY = GameWorldSingleton.Instance?.MainPlayer?.Transform?.position.y ?? cam.transform.position.y - 1.5f;

            _drawnRects.Clear();

            for (int i = 0; i < _raidDoors.Count; i++)
            {
                var door = _raidDoors[i];
                if (door == null) continue;

                string doorKeyId = door.KeyId;
                if (!KeyDatabase.IsMarked(doorKeyId)) continue;

                if (KeyMarkerPlugin.AutoClearOnUnlock.Value && door.DoorState != EDoorState.Locked)
                {
                    KeyDatabase.RemoveMark(doorKeyId);
                    continue;
                }

                int doorId = door.GetInstanceID();
                if (!_doorAnchors.TryGetValue(doorId, out Transform anchor) || anchor == null)
                {
                    anchor = CreateDoorAnchor(door);
                    _doorAnchors[doorId] = anchor;
                }

                float extraY = (_doorIsLowObject.TryGetValue(doorId, out bool isLow) && isLow) ? lowBoost : 0f;
                Vector3 worldPos = anchor.position + Vector3.up * (vOffset + extraY);
                float dist = Vector3.Distance(cam.transform.position, worldPos);
                if (dist < minDist || dist > maxDist) continue;

                Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
                bool isBehindCamera = screenPos.z <= 0f;

                float normX = screenPos.x / camW;
                float normY = screenPos.y / camH;

                float guiX = normX * screenW;
                float guiY = screenH - (normY * screenH);

                if (isBehindCamera)
                {
                    guiX = screenW - guiX;
                    guiY = screenH - guiY;
                }

                bool isOffscreen = isBehindCamera ||
                                   guiX < edgeMargin || guiX > screenW - edgeMargin ||
                                   guiY < edgeMargin || guiY > screenH - edgeMargin;

                if (isOffscreen && !showOffscreen) continue;

                bool isVisible = !fadeWalls || !_doorVisible.TryGetValue(doorId, out bool vis) || vis;
                float alphaMult = isVisible ? 1f : occMult;
                if (isOffscreen) alphaMult *= 0.85f;

                string keyDisplayName = KeyDatabase.GetMarkedName(doorKeyId);
                bool isCard = showLockIcons &&
                              (KeyDatabase.IsKeycard(doorKeyId) || (_doorIsKeycard.TryGetValue(doorId, out bool dCard) && dCard));

                bool isSafe = !isCard && showLockIcons &&
                              ((_doorIsSafe.TryGetValue(doorId, out bool dSafe) && dSafe) ||
                               keyDisplayName.IndexOf("safe", StringComparison.OrdinalIgnoreCase) >= 0);

                Color activeBaseCol = isSafe ? baseSafeCol : (isCard ? baseCardCol : baseKeyCol);
                Texture2D activeTex = isSafe ? _texSafeIcon : (isCard ? _texCardIcon : _texKeyIcon);

                Color mainCol = new Color(activeBaseCol.r, activeBaseCol.g, activeBaseCol.b, activeBaseCol.a * alphaMult);
                Color distCol = new Color(baseDistCol.r, baseDistCol.g, baseDistCol.b, baseDistCol.a * alphaMult);
                string mainHex = ColorUtility.ToHtmlStringRGBA(mainCol);
                string distHex = ColorUtility.ToHtmlStringRGBA(distCol);

                string floorArrow = string.Empty;
                if (showFloorArrows)
                {
                    float dy = anchor.position.y - playerY;
                    if (dy >= floorThresh) floorArrow = " ▲";
                    else if (dy <= -floorThresh) floorArrow = " ▼";
                }

                string richText;
                string plainShadowText;
                bool showIconHere = !isOffscreen && showLockIcons && activeTex != null;

                if (isOffscreen)
                {
                    Vector2 dirFromCenter = new Vector2(guiX - screenCenter.x, guiY - screenCenter.y);
                    if (dirFromCenter.sqrMagnitude < 0.001f)
                        dirFromCenter = Vector2.down;
                    dirFromCenter.Normalize();

                    float halfW = (screenW * 0.5f) - edgeMargin;
                    float halfH = (screenH * 0.5f) - edgeMargin;

                    float scaleX = Mathf.Abs(dirFromCenter.x) > 0.0001f ? halfW / Mathf.Abs(dirFromCenter.x) : float.MaxValue;
                    float scaleY = Mathf.Abs(dirFromCenter.y) > 0.0001f ? halfH / Mathf.Abs(dirFromCenter.y) : float.MaxValue;
                    float scale = Mathf.Min(scaleX, scaleY);

                    guiX = Mathf.Round(screenCenter.x + dirFromCenter.x * scale);
                    guiY = Mathf.Round(screenCenter.y + dirFromCenter.y * scale);

                    string edgeArrow;
                    if (Mathf.Abs(dirFromCenter.x) > Mathf.Abs(dirFromCenter.y))
                        edgeArrow = dirFromCenter.x > 0f ? "▶" : "◀";
                    else
                        edgeArrow = dirFromCenter.y > 0f ? "▼" : "▲";

                    _labelStyle.fontSize = Mathf.Max(11, baseFont - 1);
                    _shadowStyle.fontSize = _labelStyle.fontSize;

                    if (showDist)
                    {
                        richText = $"<color=#{mainHex}>{edgeArrow}</color> <color=#{distHex}>{dist:F0}m{floorArrow}</color>";
                        plainShadowText = $"{edgeArrow} {dist:F0}m{floorArrow}";
                    }
                    else
                    {
                        richText = $"<color=#{mainHex}>{edgeArrow}</color>";
                        plainShadowText = edgeArrow;
                    }
                }
                else
                {
                    guiX = Mathf.Round(guiX);
                    guiY = Mathf.Round(guiY);

                    int currentFont = baseFont;
                    if (dynScale)
                    {
                        float t = Mathf.InverseLerp(15f, 150f, dist);
                        currentFont = Mathf.Max(10, Mathf.RoundToInt(Mathf.Lerp(baseFont, baseFont * 0.72f, t)));
                    }
                    _labelStyle.fontSize = currentFont;
                    _shadowStyle.fontSize = currentFont;

                    bool displayFullName = showName;
                    if (compactMode)
                    {
                        float distFromCrosshair = Vector2.Distance(new Vector2(guiX, guiY), screenCenter);
                        bool withinRadius = distFromCrosshair <= lookRadius;
                        bool adsOk = !requireAds || isAimingDownSights;
                        displayFullName = showName && withinRadius && adsOk;
                    }

                    if (displayFullName && showDist)
                    {
                        richText = $"<color=#{mainHex}>{keyDisplayName}</color>\n<color=#{distHex}>{dist:F0}m{floorArrow}</color>";
                        plainShadowText = $"{keyDisplayName}\n{dist:F0}m{floorArrow}";
                    }
                    else if (displayFullName)
                    {
                        richText = $"<color=#{mainHex}>{keyDisplayName}</color>";
                        plainShadowText = keyDisplayName;
                    }
                    else if (showDist)
                    {
                        richText = $"<color=#{distHex}>{dist:F0}m{floorArrow}";
                        plainShadowText = $"{dist:F0}m{floorArrow}";
                    }
                    else
                    {
                        richText = string.Empty;
                        plainShadowText = string.Empty;
                    }
                }
                if (!showIconHere && string.IsNullOrEmpty(richText)) continue;
                var content = new GUIContent(richText);
                Vector2 textSize = string.IsNullOrEmpty(richText) ? Vector2.zero : _labelStyle.CalcSize(content);
                float padX = isOffscreen ? 9f : 10f;
                float padY = isOffscreen ? 4f : 6f;
                float iconSpace = (showIconHere && textSize.x > 0f) ? (iconPx + 6f) : (showIconHere ? iconPx : 0f);
                float boxW = textSize.x + padX * 2f + iconSpace;
                float boxH = Mathf.Max(textSize.y + padY * 2f, showIconHere ? iconPx + padY * 2f : 0f);
                Rect boxRect = new Rect(Mathf.Round(guiX - boxW * 0.5f), Mathf.Round(guiY - boxH * 0.5f), boxW, boxH);
                if (preventOverlap && !isOffscreen)
                {
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        bool overlapped = false;
                        for (int rIdx = 0; rIdx < _drawnRects.Count; rIdx++)
                        {
                            if (boxRect.Overlaps(_drawnRects[rIdx]))
                            {
                                boxRect.y = _drawnRects[rIdx].yMax + 3f;
                                overlapped = true;
                                break;
                            }
                        }
                        if (!overlapped) break;
                    }
                }
                _drawnRects.Add(boxRect);
                if (showBg && KeyMarkerPlugin.BackgroundOpacity.Value > 0.01f)
                {
                    _bgStyle.normal.background = isVisible ? _bgTexVisible : _bgTexOccluded;
                    GUI.Box(boxRect, GUIContent.none, _bgStyle);
                }
                if (showIconHere)
                {
                    float iconX = boxRect.x + padX;
                    bool hasTwoLines = richText.Contains("\n");
                    float targetRowCenterY = hasTwoLines
                    ? (boxRect.y + padY + (textSize.y * 0.25f))
                    : (boxRect.y + boxH * 0.5f);
                    float iconY = targetRowCenterY - (iconPx * 0.5f);
                    Rect iconRect = new Rect(Mathf.Round(iconX), Mathf.Round(iconY), iconPx, iconPx);
                    Color prevGuiColor = GUI.color;
                    GUI.color = mainCol;
                    GUI.DrawTexture(iconRect, activeTex);
                    GUI.color = prevGuiColor;
                }
                if (!string.IsNullOrEmpty(richText))
                {
                    Rect textRect = new Rect(boxRect.x + iconSpace, boxRect.y, boxRect.width - iconSpace, boxRect.height);
                    if (showOutline)
                    {
                        _shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.9f * alphaMult);
                        Rect shadowRect = new Rect(textRect.x + 1.5f, textRect.y + 1.5f, textRect.width, textRect.height);
                        GUI.Label(shadowRect, plainShadowText, _shadowStyle);
                    }
                    GUI.Label(textRect, content, _labelStyle);
                }
            }
        }
        private void EnsureStyles()
        {
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    richText = true
                };
            }
            if (_shadowStyle == null)
            {
                _shadowStyle = new GUIStyle(_labelStyle)
                {
                    richText = false
                };
            }
            float targetOpacity = KeyMarkerPlugin.BackgroundOpacity.Value;
            float targetOcc = KeyMarkerPlugin.OccludedOpacity.Value;
            if (_bgStyle == null || _bgTexVisible == null || _bgTexOccluded == null ||
            !Mathf.Approximately(_lastBgOpacity, targetOpacity) ||
            !Mathf.Approximately(_lastOccOpacity, targetOcc))
            {
                _lastBgOpacity = targetOpacity;
                _lastOccOpacity = targetOcc;
                if (_bgTexVisible == null)
                    _bgTexVisible = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _bgTexVisible.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.08f, targetOpacity));
                _bgTexVisible.Apply();
                if (_bgTexOccluded == null)
                    _bgTexOccluded = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _bgTexOccluded.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.08f, targetOpacity * targetOcc));
                _bgTexOccluded.Apply();
                if (_bgStyle == null)
                    _bgStyle = new GUIStyle(GUI.skin.box);
            }
        }
    }
}
