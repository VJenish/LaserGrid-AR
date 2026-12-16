using System;
using System.Collections.Generic;
using LaserGridAR.AR;
using LaserGridAR.Combat;
using LaserGridAR.Core;
using LaserGridAR.Networking;
using LaserGridAR.PvE;
using LaserGridAR.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace LaserGridAR.UI
{
    /// <summary>
    /// Complete UI flow for LaserGrid AR:
    /// Main Hub, Cross-Network Room Code Lobby, Pre-Match Safety Checklist,
    /// AR Spatial Calibration, Gunsmith, Supply Drops & Daily Spin, Locker, and Post-Match 3D Podium.
    /// </summary>
    public class MainMenuAndMetaUI : MonoBehaviour
    {
        public static MainMenuAndMetaUI Instance { get; private set; }

        private Font _font;
        private Transform _canvasRoot;

        // Panels
        private GameObject _mainPanel;
        private GameObject _lobbyPanel;
        private GameObject _safetyPanel;
        private GameObject _calibrationPanel;
        private GameObject _gunsmithPanel;
        private GameObject _dropsSpinPanel;
        private GameObject _lockerPanel;
        private GameObject _podiumPanel;

        // Main Hub Header
        private Text _profileHeaderText;
        private Image _xpProgressFill;
        private Text _callingCardBannerText;
        private Image _callingCardBg;

        // Lobby UI
        private GameMode _selectedMpMode = GameMode.FreeForAll;
        private bool _armoryRulesToggle = true;
        private RadarVisibilityMode _radarMode = RadarVisibilityMode.AlwaysVisible;
        private Text _lobbyStatusText;
        private Text _roomCodeDisplayText;
        private Text _lobbyPlayersText;
        private InputField _joinCodeInput;
        private InputField _playerNameInput;
        private Button _startMpMatchBtn;

        // Safety UI
        private Toggle _chkClearSpace;
        private Toggle _chkNoTraffic;
        private Toggle _chkBoundary;
        private Button _safetyProceedBtn;
        private GameMode _pendingStartMode;

        // Gunsmith UI
        private WeaponSlot _editingSlot = WeaponSlot.Primary;
        private Text _gunsmithDetailsText;
        private Text _gunsmithStatsText;
        private Transform _gunsmithListParent;

        // Drops & Spin UI
        private Text _dropsResultText;
        private Text _spinStatusText;

        // Locker UI
        private Transform _lockerListParent;

        // Podium UI
        private Text _podiumSummaryText;
        private GameObject _podium3DStage;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void BuildAllPanels(Transform canvasRoot)
        {
            _canvasRoot = canvasRoot;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            BuildMainPanel();
            BuildLobbyPanel();
            BuildSafetyPanel();
            BuildCalibrationPanel();
            BuildGunsmithPanel();
            BuildDropsAndSpinPanel();
            BuildLockerPanel();
            BuildPodiumPanel();

            HookEvents();
            ShowOnlyPanel(_mainPanel);
            RefreshHeader();
        }

        public void ReturnToMainMenu()
        {
            WaveDefenseManager.Instance?.StopSoloRun();
            ArenaPickupSpawner.Instance?.ClearPickups();
            if (_podium3DStage != null) Destroy(_podium3DStage);
            RelayLobbyService.Instance?.LeaveRoom();
            CombatHUDController.Instance?.SetHUDVisible(false);
            ShowOnlyPanel(_mainPanel);
            RefreshHeader();
        }

        private void HookEvents()
        {
            if (RelayLobbyService.Instance != null)
            {
                RelayLobbyService.Instance.OnStatusMessage += msg =>
                {
                    if (_lobbyStatusText != null) _lobbyStatusText.text = msg;
                };
                RelayLobbyService.Instance.OnLobbyPlayersUpdated += players =>
                {
                    if (_lobbyPlayersText != null)
                        _lobbyPlayersText.text = "CONNECTED PLAYERS:\n• " + string.Join("\n• ", players);
                };
            }

            if (SharedOriginCalibrator.Instance != null)
            {
                SharedOriginCalibrator.Instance.OnOriginCalibrated += OnSpatialCalibrated;
            }

            if (NetworkMatchManager.Instance != null)
            {
                NetworkMatchManager.Instance.OnPhaseChanged += phase =>
                {
                    if (phase == MatchPhase.InProgress) EnterCombatHUD();
                    else if (phase == MatchPhase.PostMatchPodium) ShowPostMatchPodium();
                };
            }
        }

        private void ShowOnlyPanel(GameObject target)
        {
            GameObject[] all = { _mainPanel, _lobbyPanel, _safetyPanel, _calibrationPanel, _gunsmithPanel, _dropsSpinPanel, _lockerPanel, _podiumPanel };
            foreach (var p in all)
            {
                if (p != null) p.SetActive(p == target);
            }
        }

        private void RefreshHeader()
        {
            var p = SaveSystem.Load();
            int lvl = ProgressionSystem.GetLevelFromXP(p.TotalXP);
            string title = ProgressionSystem.GetRankTitle(lvl);
            if (_profileHeaderText != null)
            {
                _profileHeaderText.text = $"{p.PlayerName}  |  LVL {lvl} ({title})  |  {p.LBucks} L-BUCKS  |  DROPS: {p.SupplyDropsCount}  |  BEST WAVE: {p.HighestWaveReached}";
            }
            if (_xpProgressFill != null)
            {
                _xpProgressFill.fillAmount = ProgressionSystem.GetLevelProgress01(p.TotalXP);
            }
            var card = WeaponCatalog.GetCosmetic(p.EquippedCallingCardId);
            var badge = WeaponCatalog.GetCosmetic(p.EquippedBadgeId);
            if (_callingCardBannerText != null)
            {
                _callingCardBannerText.text = $"[{badge.DisplayName}]  {card.DisplayName} — {card.Tagline}";
            }
            if (_callingCardBg != null)
            {
                _callingCardBg.color = card.PrimaryColor;
            }
        }

        // ---------------- MAIN HUB ----------------
        private void BuildMainPanel()
        {
            _mainPanel = CreateFullscreenPanel("MainMenuPanel", new Color(0.03f, 0.06f, 0.11f, 0.90f));

            CreateLabel(_mainPanel.transform, "LASERGRID AR", 34, TextAnchor.UpperLeft, new Vector2(36f, -24f), new Vector2(420f, 46f), new Color(0.18f, 0.95f, 1f), true);
            _profileHeaderText = CreateLabel(_mainPanel.transform, "", 16, TextAnchor.UpperLeft, new Vector2(36f, -74f), new Vector2(900f, 28f), Color.white, true);

            var xpBg = CreateRect(_mainPanel.transform, "XPBarBg", new Vector2(0f, 1f), new Vector2(36f, -104f), new Vector2(420f, 8f), new Color(0.15f, 0.22f, 0.3f));
            var xpFillGo = CreateRect(xpBg.transform, "XPFill", Vector2.zero, Vector2.zero, new Vector2(420f, 8f), new Color(0.2f, 0.95f, 1f));
            _xpProgressFill = xpFillGo.GetComponent<Image>();
            _xpProgressFill.type = Image.Type.Filled;
            _xpProgressFill.fillMethod = Image.FillMethod.Horizontal;

            var cardGo = CreateRect(_mainPanel.transform, "CallingCardBanner", new Vector2(0f, 1f), new Vector2(36f, -124f), new Vector2(480f, 38f), new Color(0.08f, 0.25f, 0.45f));
            _callingCardBg = cardGo.GetComponent<Image>();
            _callingCardBannerText = CreateLabel(cardGo.transform, "Grid Runner", 14, TextAnchor.MiddleLeft, new Vector2(12f, 0f), new Vector2(460f, 36f), Color.white);

            // Mode & Feature Buttons
            CreateMenuButton(_mainPanel.transform, "SOLO MODE: DRONE WAVES (1-100)", new Vector2(36f, -185f), new Vector2(360f, 64f), new Color(0.12f, 0.58f, 0.85f), () =>
            {
                _pendingStartMode = GameMode.SoloPvE;
                OpenSafetyChecklist();
            });

            CreateMenuButton(_mainPanel.transform, "MULTIPLAYER (ROOM CODE FFA / 3v3)", new Vector2(36f, -264f), new Vector2(360f, 64f), new Color(0.85f, 0.28f, 0.32f), () =>
            {
                ShowOnlyPanel(_lobbyPanel);
            });

            CreateMenuButton(_mainPanel.transform, "GUNSMITH & LOADOUTS", new Vector2(420f, -185f), new Vector2(280f, 64f), new Color(0.18f, 0.28f, 0.40f), () =>
            {
                RefreshGunsmithUI();
                ShowOnlyPanel(_gunsmithPanel);
            });

            CreateMenuButton(_mainPanel.transform, "SUPPLY DROPS & DAILY SPIN", new Vector2(420f, -264f), new Vector2(280f, 64f), new Color(0.55f, 0.32f, 0.78f), () =>
            {
                RefreshDropsSpinUI();
                ShowOnlyPanel(_dropsSpinPanel);
            });

            CreateMenuButton(_mainPanel.transform, "LOCKER (CARDS & BADGES)", new Vector2(420f, -342f), new Vector2(280f, 56f), new Color(0.22f, 0.34f, 0.36f), () =>
            {
                RefreshLockerUI();
                ShowOnlyPanel(_lockerPanel);
            });
        }

        // ---------------- ROOM-CODE MULTIPLAYER LOBBY ----------------
        private void BuildLobbyPanel()
        {
            _lobbyPanel = CreateFullscreenPanel("LobbyPanel", new Color(0.03f, 0.06f, 0.11f, 0.94f));
            CreateLabel(_lobbyPanel.transform, "CROSS-NETWORK ROOM LOBBY", 26, TextAnchor.UpperLeft, new Vector2(36f, -24f), new Vector2(560f, 38f), Color.cyan, true);

            _playerNameInput = CreateInput(_lobbyPanel.transform, SaveSystem.Load().PlayerName, "Operative Name", new Vector2(36f, -76f), new Vector2(260f, 40f));
            _playerNameInput.onEndEdit.AddListener(val =>
            {
                if (!string.IsNullOrWhiteSpace(val))
                {
                    var p = SaveSystem.Load();
                    p.PlayerName = val.Trim();
                    SaveSystem.Save();
                }
            });

            // Host Settings
            var modeBtn = CreateMenuButton(_lobbyPanel.transform, "MODE: FREE FOR ALL (4P)", new Vector2(36f, -132f), new Vector2(320f, 46f), new Color(0.16f, 0.32f, 0.48f), null);
            modeBtn.GetComponent<Button>().onClick.AddListener(() =>
            {
                _selectedMpMode = _selectedMpMode == GameMode.FreeForAll ? GameMode.Teams3v3 : GameMode.FreeForAll;
                modeBtn.GetComponentInChildren<Text>().text = _selectedMpMode == GameMode.FreeForAll ? "MODE: FREE FOR ALL (4P)" : "MODE: TEAMS (3v3)";
            });

            var armoryBtn = CreateMenuButton(_lobbyPanel.transform, "ARMORY RULES: ON (GUNSMITH STATS)", new Vector2(36f, -188f), new Vector2(320f, 46f), new Color(0.16f, 0.32f, 0.48f), null);
            armoryBtn.GetComponent<Button>().onClick.AddListener(() =>
            {
                _armoryRulesToggle = !_armoryRulesToggle;
                armoryBtn.GetComponentInChildren<Text>().text = _armoryRulesToggle ? "ARMORY RULES: ON (GUNSMITH STATS)" : "ARMORY RULES: OFF (BASE STATS)";
            });

            var radarBtn = CreateMenuButton(_lobbyPanel.transform, "MAP RADAR: ALWAYS SHOW PLAYERS", new Vector2(36f, -244f), new Vector2(320f, 46f), new Color(0.16f, 0.32f, 0.48f), null);
            radarBtn.GetComponent<Button>().onClick.AddListener(() =>
            {
                _radarMode = (RadarVisibilityMode)(((int)_radarMode + 1) % 3);
                radarBtn.GetComponentInChildren<Text>().text = _radarMode switch
                {
                    RadarVisibilityMode.AlwaysVisible => "MAP RADAR: ALWAYS SHOW PLAYERS",
                    RadarVisibilityMode.PingOnFire => "MAP RADAR: PING ON FIRE",
                    _ => "MAP RADAR: PROXIMITY (8m)"
                };
            });

            CreateMenuButton(_lobbyPanel.transform, "HOST ROOM (GENERATE CODE)", new Vector2(36f, -304f), new Vector2(320f, 52f), new Color(0.15f, 0.65f, 0.42f), async () =>
            {
                var cfg = MatchConfig.Default(_selectedMpMode);
                cfg.ArmoryRulesEnabled = _armoryRulesToggle;
                cfg.RadarMode = _radarMode;
                string code = await RelayLobbyService.Instance.CreateRoomAsync(cfg, SaveSystem.Load().PlayerName);
                if (!string.IsNullOrEmpty(code))
                {
                    _roomCodeDisplayText.text = $"ROOM CODE: {code}";
                    _startMpMatchBtn.interactable = true;
                }
            });

            // Join via Code (Right column)
            _joinCodeInput = CreateInput(_lobbyPanel.transform, "", "ENTER ROOM CODE...", new Vector2(400f, -76f), new Vector2(240f, 42f));
            CreateMenuButton(_lobbyPanel.transform, "JOIN ROOM BY CODE", new Vector2(400f, -132f), new Vector2(240f, 48f), new Color(0.85f, 0.45f, 0.14f), async () =>
            {
                bool ok = await RelayLobbyService.Instance.JoinRoomByCodeAsync(_joinCodeInput.text, SaveSystem.Load().PlayerName);
                if (ok)
                {
                    _roomCodeDisplayText.text = $"JOINED: {RelayLobbyService.Instance.CurrentRoomCode}";
                    _pendingStartMode = RelayLobbyService.Instance.ActiveConfig.Mode;
                    OpenSafetyChecklist();
                }
            });

            _roomCodeDisplayText = CreateLabel(_lobbyPanel.transform, "ROOM CODE: ----", 22, TextAnchor.UpperLeft, new Vector2(400f, -195f), new Vector2(360f, 34f), Color.yellow, true);
            _lobbyPlayersText = CreateLabel(_lobbyPanel.transform, "CONNECTED PLAYERS:\n• Waiting...", 15, TextAnchor.UpperLeft, new Vector2(400f, -236f), new Vector2(380f, 150f), Color.white, true);
            _lobbyStatusText = CreateLabel(_lobbyPanel.transform, "Players can connect from any mobile network via Room Code.", 14, TextAnchor.LowerLeft, new Vector2(36f, 22f), new Vector2(620f, 28f), new Color(0.65f, 0.9f, 1f));

            var startGo = CreateMenuButton(_lobbyPanel.transform, "LAUNCH MATCH (ALL PLAYERS)", new Vector2(400f, -380f), new Vector2(280f, 52f), new Color(0.14f, 0.65f, 0.95f), () =>
            {
                _pendingStartMode = _selectedMpMode;
                OpenSafetyChecklist();
            });
            _startMpMatchBtn = startGo.GetComponent<Button>();
            _startMpMatchBtn.interactable = false;

            CreateMenuButton(_lobbyPanel.transform, "BACK", new Vector2(36f, -380f), new Vector2(140f, 48f), new Color(0.32f, 0.2f, 0.24f), () =>
            {
                RelayLobbyService.Instance?.LeaveRoom();
                ShowOnlyPanel(_mainPanel);
            });
        }

        // ---------------- PRE-MATCH SAFETY PROMPT ----------------
        private void BuildSafetyPanel()
        {
            _safetyPanel = CreateFullscreenPanel("SafetyChecklistPanel", new Color(0.08f, 0.05f, 0.04f, 0.95f));
            CreateLabel(_safetyPanel.transform, "AR PLAY SPACE SAFETY CHECKLIST", 26, TextAnchor.UpperLeft, new Vector2(40f, -28f), new Vector2(600f, 40f), new Color(1f, 0.78f, 0.2f), true);

            _chkClearSpace = CreateCheckbox(_safetyPanel.transform, "Floor is clear of trip hazards, cables, glass, and sharp furniture.", new Vector2(40f, -96f));
            _chkNoTraffic = CreateCheckbox(_safetyPanel.transform, "Playing away from stairs, balconies, open roads, and moving vehicles.", new Vector2(40f, -152f));
            _chkBoundary = CreateCheckbox(_safetyPanel.transform, "All players agreed on physical play boundaries (~12m radius).", new Vector2(40f, -208f));

            void CheckReady(bool _) => _safetyProceedBtn.interactable = _chkClearSpace.isOn && _chkNoTraffic.isOn && _chkBoundary.isOn;
            _chkClearSpace.onValueChanged.AddListener(CheckReady);
            _chkNoTraffic.onValueChanged.AddListener(CheckReady);
            _chkBoundary.onValueChanged.AddListener(CheckReady);

            var procGo = CreateMenuButton(_safetyPanel.transform, "CONTINUE TO AR SYNC", new Vector2(40f, -290f), new Vector2(300f, 56f), new Color(0.16f, 0.72f, 0.38f), () =>
            {
                if (_pendingStartMode == GameMode.SoloPvE)
                {
                    RelayLobbyService.Instance?.StartOfflineSoloSession();
                }
                ShowOnlyPanel(_calibrationPanel);
                SharedOriginCalibrator.Instance?.BeginCalibration(12f);
            });
            _safetyProceedBtn = procGo.GetComponent<Button>();
            _safetyProceedBtn.interactable = false;

            CreateMenuButton(_safetyPanel.transform, "CANCEL", new Vector2(360f, -290f), new Vector2(150f, 56f), new Color(0.35f, 0.2f, 0.2f), () => ShowOnlyPanel(_mainPanel));
        }

        private void OpenSafetyChecklist()
        {
            _chkClearSpace.isOn = false;
            _chkNoTraffic.isOn = false;
            _chkBoundary.isOn = false;
            _safetyProceedBtn.interactable = false;
            ShowOnlyPanel(_safetyPanel);
        }

        // ---------------- SPATIAL CALIBRATION ----------------
        private void BuildCalibrationPanel()
        {
            _calibrationPanel = CreateFullscreenPanel("CalibrationPanel", new Color(0.02f, 0.06f, 0.1f, 0.55f));
            CreateLabel(_calibrationPanel.transform, "SPATIAL ARENA CALIBRATION", 24, TextAnchor.UpperCenter, new Vector2(0f, -32f), new Vector2(640f, 36f), Color.cyan, true);
            CreateLabel(_calibrationPanel.transform,
                "Point your camera at the shared LaserGrid Anchor Marker to auto-align with friends,\nOR stand at the arena center facing the agreed wall and tap LOCK ORIGIN HERE.",
                16, TextAnchor.MiddleCenter, new Vector2(0f, 20f), new Vector2(700f, 70f), Color.white);

            CreateMenuButton(_calibrationPanel.transform, "LOCK ARENA ORIGIN HERE (MANUAL SYNC)", new Vector2(-175f, -310f), new Vector2(350f, 58f), new Color(0.14f, 0.72f, 0.95f), () =>
            {
                SharedOriginCalibrator.Instance?.CalibrateManuallyAtCurrentPose();
            }, centerAnchor: true);
        }

        private void OnSpatialCalibrated()
        {
            if (NetworkMatchManager.Instance != null && NetworkMatchManager.Instance.IsServer)
            {
                NetworkMatchManager.Instance.BeginMatchFromCalibrationServer();
            }
            else
            {
                EnterCombatHUD();
            }
        }

        private void EnterCombatHUD()
        {
            ShowOnlyPanel(null);
            CombatHUDController.Instance?.SetHUDVisible(true);
            FirstPersonWeaponController.Instance?.LoadLoadoutFromProfile();
            TacticalGearController.Instance?.RefreshFromProfile();

            float radius = SharedOriginCalibrator.Instance != null ? SharedOriginCalibrator.Instance.ArenaRadiusMeters : 12f;
            ArenaPickupSpawner.Instance?.SpawnArenaPickups(radius);

            if (NetworkMatchManager.Instance != null && NetworkMatchManager.Instance.CurrentMode == GameMode.SoloPvE)
            {
                WaveDefenseManager.Instance?.StartSoloRun();
            }
        }

        // ---------------- GUNSMITH ----------------
        private void BuildGunsmithPanel()
        {
            _gunsmithPanel = CreateFullscreenPanel("GunsmithPanel", new Color(0.04f, 0.06f, 0.1f, 0.96f));
            CreateLabel(_gunsmithPanel.transform, "GUNSMITH & LOADOUTS", 26, TextAnchor.UpperLeft, new Vector2(28f, -20f), new Vector2(400f, 36f), Color.cyan, true);

            CreateMenuButton(_gunsmithPanel.transform, "EDIT PRIMARY", new Vector2(28f, -68f), new Vector2(170f, 40f), new Color(0.18f, 0.45f, 0.75f), () => { _editingSlot = WeaponSlot.Primary; RefreshGunsmithUI(); });
            CreateMenuButton(_gunsmithPanel.transform, "EDIT SECONDARY", new Vector2(208f, -68f), new Vector2(170f, 40f), new Color(0.18f, 0.45f, 0.75f), () => { _editingSlot = WeaponSlot.Secondary; RefreshGunsmithUI(); });

            var listGo = CreateRect(_gunsmithPanel.transform, "GunsmithScrollList", new Vector2(0f, 1f), new Vector2(28f, -120f), new Vector2(540f, 290f), new Color(0.06f, 0.1f, 0.16f));
            _gunsmithListParent = listGo.transform;

            _gunsmithDetailsText = CreateLabel(_gunsmithPanel.transform, "", 15, TextAnchor.UpperLeft, new Vector2(590f, -72f), new Vector2(360f, 150f), Color.white, true);
            _gunsmithStatsText = CreateLabel(_gunsmithPanel.transform, "", 14, TextAnchor.UpperLeft, new Vector2(590f, -220f), new Vector2(360f, 180f), new Color(0.6f, 0.95f, 1f), true);

            CreateMenuButton(_gunsmithPanel.transform, "CYCLE TACTICAL GEAR", new Vector2(590f, -380f), new Vector2(220f, 44f), new Color(0.75f, 0.45f, 0.14f), () =>
            {
                var p = SaveSystem.Load();
                p.EquippedTactical = (TacticalType)(((int)p.EquippedTactical + 1) % 5);
                SaveSystem.Save();
                RefreshGunsmithUI();
            });

            CreateMenuButton(_gunsmithPanel.transform, "BACK", new Vector2(28f, -420f), new Vector2(140f, 42f), new Color(0.35f, 0.2f, 0.2f), () =>
            {
                RefreshHeader();
                ShowOnlyPanel(_mainPanel);
            });
        }

        private void RefreshGunsmithUI()
        {
            foreach (Transform child in _gunsmithListParent) Destroy(child.gameObject);
            var p = SaveSystem.Load();
            string weaponId = _editingSlot == WeaponSlot.Primary ? p.PrimaryWeaponId : p.SecondaryWeaponId;
            var wpn = WeaponCatalog.GetWeapon(weaponId);
            var cfg = SaveSystem.GetOrCreateWeaponConfig(p, weaponId);
            var stats = GunsmithCalculator.ComputeStats(wpn, cfg.GetAttachmentIds(), cfg.TracerId, true);
            var tac = WeaponCatalog.GetTactical(p.EquippedTactical);

            _gunsmithDetailsText.text = $"SLOT: {_editingSlot}\nWEAPON: {wpn.DisplayName}\nL-BUCKS: {p.LBucks}\nTACTICAL: {tac.DisplayName}\nSKIN: {WeaponCatalog.GetCosmetic(cfg.SkinId).DisplayName} | TRACER: {WeaponCatalog.GetCosmetic(cfg.TracerId).DisplayName}";
            _gunsmithStatsText.text = $"DAMAGE: {stats.Damage:F0} (x{stats.HeadshotMultiplier:F1} CRIT)\nRPM: {stats.FireRateRPM:F0} | MAG: {stats.MagazineSize}\nRANGE: {stats.EffectiveRangeMeters:F0}m\nRECOIL: {stats.RecoilKick:F2} | SPREAD: {stats.RecoilSpread:F2}\nRELOAD: {stats.ReloadTimeSeconds:F2}s";

            float y = -8f;
            // Weapons matching slot
            foreach (var w in WeaponCatalog.Weapons)
            {
                if (w.AllowedSlot != _editingSlot) continue;
                bool owned = p.UnlockedIds.Contains(w.Id);
                string lbl = owned ? $"EQUIP {w.DisplayName}" : $"BUY {w.DisplayName} ({w.UnlockCostLBucks} LB)";
                CreateInlineRow(_gunsmithListParent, lbl, y, weaponId == w.Id, () =>
                {
                    if (!owned)
                    {
                        if (p.LBucks < w.UnlockCostLBucks) return;
                        p.LBucks -= w.UnlockCostLBucks;
                        p.UnlockedIds.Add(w.Id);
                    }
                    if (_editingSlot == WeaponSlot.Primary) p.PrimaryWeaponId = w.Id;
                    else p.SecondaryWeaponId = w.Id;
                    SaveSystem.Save();
                    RefreshGunsmithUI();
                });
                y -= 34f;
            }

            // Attachments cycle per slot
            foreach (AttachmentSlot slot in Enum.GetValues(typeof(AttachmentSlot)))
            {
                string currentAtt = cfg.GetAttachment(slot);
                string attName = string.IsNullOrEmpty(currentAtt) ? "None" : WeaponCatalog.GetAttachment(currentAtt).DisplayName;
                CreateInlineRow(_gunsmithListParent, $"{slot}: {attName} [TAP TO CYCLE]", y, false, () =>
                {
                    CycleAttachment(p, cfg, slot);
                    SaveSystem.Save();
                    RefreshGunsmithUI();
                });
                y -= 32f;
            }

            // Skin & Tracer cycles
            CreateInlineRow(_gunsmithListParent, $"SKIN: {WeaponCatalog.GetCosmetic(cfg.SkinId).DisplayName} [CYCLE]", y, false, () =>
            {
                cfg.SkinId = CycleCosmetic(p, "Skin", cfg.SkinId);
                SaveSystem.Save();
                RefreshGunsmithUI();
            });
            y -= 32f;

            CreateInlineRow(_gunsmithListParent, $"TRACER: {WeaponCatalog.GetCosmetic(cfg.TracerId).DisplayName} [CYCLE]", y, false, () =>
            {
                cfg.TracerId = CycleCosmetic(p, "Tracer", cfg.TracerId);
                SaveSystem.Save();
                RefreshGunsmithUI();
            });
        }

        private void CycleAttachment(PlayerProfileData p, WeaponLoadoutConfig cfg, AttachmentSlot slot)
        {
            var matching = new List<AttachmentDefinition>();
            foreach (var a in WeaponCatalog.Attachments)
            {
                if (a.Slot == slot) matching.Add(a);
            }
            if (matching.Count == 0) return;
            string cur = cfg.GetAttachment(slot);
            int idx = matching.FindIndex(a => a.Id == cur);
            int next = (idx + 1) % matching.Count;
            var chosen = matching[next];
            if (!p.UnlockedIds.Contains(chosen.Id))
            {
                if (p.LBucks >= chosen.UnlockCostLBucks)
                {
                    p.LBucks -= chosen.UnlockCostLBucks;
                    p.UnlockedIds.Add(chosen.Id);
                }
                else return;
            }
            cfg.SetAttachment(slot, chosen.Id);
        }

        private string CycleCosmetic(PlayerProfileData p, string category, string currentId)
        {
            var items = new List<CosmeticItemDefinition>();
            foreach (var c in WeaponCatalog.Cosmetics)
            {
                if (c.Category == category && p.UnlockedIds.Contains(c.Id)) items.Add(c);
            }
            if (items.Count == 0) return currentId;
            int idx = items.FindIndex(i => i.Id == currentId);
            return items[(idx + 1) % items.Count].Id;
        }

        // ---------------- SUPPLY DROPS & DAILY SPIN ----------------
        private void BuildDropsAndSpinPanel()
        {
            _dropsSpinPanel = CreateFullscreenPanel("DropsSpinPanel", new Color(0.05f, 0.04f, 0.11f, 0.96f));
            CreateLabel(_dropsSpinPanel.transform, "SUPPLY DROPS & DAILY SPIN", 26, TextAnchor.UpperLeft, new Vector2(36f, -24f), new Vector2(460f, 38f), new Color(0.85f, 0.45f, 1f), true);

            _dropsResultText = CreateLabel(_dropsSpinPanel.transform, "Open Supply Drops to unlock skins, tracers, cards, and badges!", 17, TextAnchor.MiddleLeft, new Vector2(36f, -90f), new Vector2(620f, 60f), Color.white, true);
            CreateMenuButton(_dropsSpinPanel.transform, "OPEN SUPPLY DROP", new Vector2(36f, -165f), new Vector2(260f, 56f), new Color(0.62f, 0.28f, 0.88f), () =>
            {
                var p = SaveSystem.Load();
                var reward = ProgressionSystem.OpenSupplyDrop(p);
                SaveSystem.Save();
                _dropsResultText.text = $"[{reward.Rarity}] {reward.Title}  (+{reward.BonusLBucks} L-Bucks)  |  Drops Left: {p.SupplyDropsCount}";
                RefreshDropsSpinUI();
            });

            _spinStatusText = CreateLabel(_dropsSpinPanel.transform, "DAILY SPIN READY!", 17, TextAnchor.MiddleLeft, new Vector2(36f, -245f), new Vector2(620f, 50f), Color.yellow, true);
            CreateMenuButton(_dropsSpinPanel.transform, "SPIN DAILY WHEEL", new Vector2(36f, -305f), new Vector2(260f, 56f), new Color(0.92f, 0.65f, 0.12f), () =>
            {
                var p = SaveSystem.Load();
                if (!ProgressionSystem.CanClaimDailySpin(p, out var rem))
                {
                    _spinStatusText.text = $"Next Daily Spin in {rem.Hours:D2}h {rem.Minutes:D2}m";
                    return;
                }
                p.LastDailySpinUtcTicks = DateTime.UtcNow.Ticks;
                int[] prizes = { 100, 150, 250, 400, 750 };
                int wonLB = prizes[UnityEngine.Random.Range(0, prizes.Length)];
                p.LBucks += wonLB;
                if (wonLB >= 400) p.SupplyDropsCount += 1;
                SaveSystem.Save();
                _spinStatusText.text = wonLB >= 400
                    ? $"JACKPOT! +{wonLB} L-Bucks & +1 Supply Drop!"
                    : $"WON +{wonLB} L-Bucks!";
                RefreshHeader();
            });

            CreateMenuButton(_dropsSpinPanel.transform, "BACK", new Vector2(36f, -390f), new Vector2(140f, 46f), new Color(0.35f, 0.2f, 0.2f), () =>
            {
                RefreshHeader();
                ShowOnlyPanel(_mainPanel);
            });
        }

        private void RefreshDropsSpinUI()
        {
            var p = SaveSystem.Load();
            if (!ProgressionSystem.CanClaimDailySpin(p, out var rem))
                _spinStatusText.text = $"Daily Spin Cooldown: {rem.Hours:D2}h {rem.Minutes:D2}m  |  Drops Available: {p.SupplyDropsCount}";
            else
                _spinStatusText.text = $"DAILY SPIN READY!  |  Drops Available: {p.SupplyDropsCount}";
        }

        // ---------------- LOCKER ----------------
        private void BuildLockerPanel()
        {
            _lockerPanel = CreateFullscreenPanel("LockerPanel", new Color(0.04f, 0.08f, 0.1f, 0.96f));
            CreateLabel(_lockerPanel.transform, "OPERATIVE LOCKER (CALLING CARDS & BADGES)", 24, TextAnchor.UpperLeft, new Vector2(36f, -24f), new Vector2(680f, 36f), Color.cyan, true);
            var list = CreateRect(_lockerPanel.transform, "LockerList", new Vector2(0f, 1f), new Vector2(36f, -80f), new Vector2(660f, 290f), new Color(0.06f, 0.1f, 0.15f));
            _lockerListParent = list.transform;

            CreateMenuButton(_lockerPanel.transform, "BACK", new Vector2(36f, -390f), new Vector2(140f, 46f), new Color(0.35f, 0.2f, 0.2f), () =>
            {
                RefreshHeader();
                ShowOnlyPanel(_mainPanel);
            });
        }

        private void RefreshLockerUI()
        {
            foreach (Transform c in _lockerListParent) Destroy(c.gameObject);
            var p = SaveSystem.Load();
            float y = -10f;
            foreach (var item in WeaponCatalog.Cosmetics)
            {
                if (item.Category != "CallingCard" && item.Category != "Badge") continue;
                bool owned = p.UnlockedIds.Contains(item.Id);
                bool equipped = p.EquippedCallingCardId == item.Id || p.EquippedBadgeId == item.Id;
                string txt = equipped ? $"[EQUIPPED] {item.Category}: {item.DisplayName}"
                    : owned ? $"EQUIP {item.Category}: {item.DisplayName}"
                    : $"BUY {item.Category}: {item.DisplayName} ({item.CostLBucks} LB)";
                CreateInlineRow(_lockerListParent, txt, y, equipped, () =>
                {
                    if (!owned)
                    {
                        if (p.LBucks < item.CostLBucks) return;
                        p.LBucks -= item.CostLBucks;
                        p.UnlockedIds.Add(item.Id);
                    }
                    if (item.Category == "CallingCard") p.EquippedCallingCardId = item.Id;
                    else p.EquippedBadgeId = item.Id;
                    SaveSystem.Save();
                    RefreshLockerUI();
                });
                y -= 34f;
            }
        }

        // ---------------- POST-MATCH 3D PODIUM ----------------
        private void BuildPodiumPanel()
        {
            _podiumPanel = CreateFullscreenPanel("PodiumPanel", new Color(0.02f, 0.05f, 0.1f, 0.72f));
            CreateLabel(_podiumPanel.transform, "MATCH COMPLETE — OPERATIVE PODIUM", 28, TextAnchor.UpperCenter, new Vector2(0f, -26f), new Vector2(680f, 40f), new Color(1f, 0.85f, 0.2f), true);
            _podiumSummaryText = CreateLabel(_podiumPanel.transform, "", 16, TextAnchor.MiddleCenter, new Vector2(0f, -40f), new Vector2(720f, 180f), Color.white);

            CreateMenuButton(_podiumPanel.transform, "RETURN TO LOBBY", new Vector2(-120f, -380f), new Vector2(240f, 54f), new Color(0.14f, 0.6f, 0.9f), ReturnToMainMenu, centerAnchor: true);
        }

        private void ShowPostMatchPodium()
        {
            CombatHUDController.Instance?.SetHUDVisible(false);
            WaveDefenseManager.Instance?.StopSoloRun();
            ArenaPickupSpawner.Instance?.ClearPickups();

            var sorted = new List<NetworkPlayerAvatar>(NetworkPlayerAvatar.AllPlayers);
            sorted.Sort((a, b) => b.Eliminations.Value.CompareTo(a.Eliminations.Value));

            var lines = new List<string>();
            if (sorted.Count == 0 && WaveDefenseManager.Instance != null)
            {
                lines.Add($"#1 {SaveSystem.Load().PlayerName} — Wave {WaveDefenseManager.Instance.CurrentWave} | {WaveDefenseManager.Instance.SoloEliminations} Drone Kills");
            }
            else
            {
                for (int i = 0; i < Mathf.Min(3, sorted.Count); i++)
                {
                    var pl = sorted[i];
                    lines.Add($"#{i + 1}  {pl.PlayerName.Value}  —  {pl.Eliminations.Value} Eliminations  ({pl.Deaths.Value} Deaths)");
                }
            }
            _podiumSummaryText.text = string.Join("\n", lines);

            if (_podium3DStage != null) Destroy(_podium3DStage);
            Camera cam = ARSessionController.Instance != null ? ARSessionController.Instance.ARCamera : Camera.main;
            if (cam != null)
            {
                _podium3DStage = ProceduralModelFactory.CreatePostMatchPodium(
                    cam.transform.position + cam.transform.forward * 2.8f - Vector3.up * 0.65f,
                    cam.transform.rotation);
            }

            ShowOnlyPanel(_podiumPanel);
        }

        // ---------------- UI HELPERS ----------------
        private GameObject CreateFullscreenPanel(string name, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_canvasRoot, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = bg;
            return go;
        }

        private GameObject CreateRect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.pivot = anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            go.GetComponent<Image>().color = col;
            return go;
        }

        private Text CreateLabel(Transform parent, string txt, int size, TextAnchor align, Vector2 pos, Vector2 box, Color col, bool topAnchor = false)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            if (topAnchor)
            {
                float ax = align == TextAnchor.UpperCenter ? 0.5f : 0f;
                r.anchorMin = new Vector2(ax, 1f);
                r.anchorMax = new Vector2(ax, 1f);
                r.pivot = new Vector2(ax, 1f);
            }
            r.anchoredPosition = pos;
            r.sizeDelta = box;
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.text = txt;
            t.fontSize = size;
            t.alignment = align;
            t.color = col;
            return t;
        }

        private GameObject CreateMenuButton(Transform parent, string label, Vector2 pos, Vector2 size, Color col, UnityEngine.Events.UnityAction onClick, bool centerAnchor = false)
        {
            var go = new GameObject($"Btn_{label}", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            Vector2 anch = centerAnchor ? new Vector2(0.5f, 1f) : new Vector2(0f, 1f);
            r.anchorMin = anch;
            r.anchorMax = anch;
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            go.GetComponent<Image>().color = col;
            CreateLabel(go.transform, label, 15, TextAnchor.MiddleCenter, Vector2.zero, size, Color.white);
            if (onClick != null) go.GetComponent<Button>().onClick.AddListener(onClick);
            return go;
        }

        private void CreateInlineRow(Transform parent, string label, float yPos, bool highlighted, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("RowBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, yPos);
            r.sizeDelta = new Vector2(-16f, 28f);
            go.GetComponent<Image>().color = highlighted ? new Color(0.14f, 0.5f, 0.65f) : new Color(0.12f, 0.17f, 0.24f);
            CreateLabel(go.transform, label, 13, TextAnchor.MiddleLeft, new Vector2(10f, 0f), new Vector2(500f, 28f), Color.white);
            go.GetComponent<Button>().onClick.AddListener(onClick);
        }

        private InputField CreateInput(Transform parent, string initial, string placeholder, Vector2 pos, Vector2 size)
        {
            var go = CreateRect(parent, "InputField", new Vector2(0f, 1f), pos, size, new Color(0.1f, 0.14f, 0.2f));
            var input = go.AddComponent<InputField>();
            var text = CreateLabel(go.transform, "", 16, TextAnchor.MiddleLeft, new Vector2(10f, 0f), size - new Vector2(20f, 0f), Color.white);
            var ph = CreateLabel(go.transform, placeholder, 15, TextAnchor.MiddleLeft, new Vector2(10f, 0f), size - new Vector2(20f, 0f), new Color(0.55f, 0.6f, 0.68f));
            input.textComponent = text;
            input.placeholder = ph;
            input.text = initial;
            return input;
        }

        private Toggle CreateCheckbox(Transform parent, string caption, Vector2 pos)
        {
            var root = new GameObject("Checkbox", typeof(RectTransform), typeof(Toggle));
            root.transform.SetParent(parent, false);
            var r = root.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(700f, 36f);

            var box = CreateRect(root.transform, "Box", new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(28f, 28f), new Color(0.2f, 0.28f, 0.36f));
            var check = CreateRect(box.transform, "Check", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f), new Color(0.2f, 0.95f, 0.45f));
            check.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0.5f);

            var tog = root.GetComponent<Toggle>();
            tog.targetGraphic = box.GetComponent<Image>();
            tog.graphic = check.GetComponent<Image>();
            tog.isOn = false;

            CreateLabel(root.transform, caption, 16, TextAnchor.MiddleLeft, new Vector2(46f, 0f), new Vector2(650f, 36f), Color.white);
            return tog;
        }
    }
}
