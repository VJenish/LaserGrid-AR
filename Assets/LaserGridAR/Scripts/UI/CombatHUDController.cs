using System.Collections.Generic;
using LaserGridAR.Combat;
using LaserGridAR.Core;
using LaserGridAR.Networking;
using LaserGridAR.PvE;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LaserGridAR.UI
{
    /// <summary>
    /// Full first-person AR HUD:
    /// - Center dynamic aiming reticle + hit-markers
    /// - Left 500 HP + Energy Shield bar + Red damage vignette + Flashbang white-out
    /// - Top-Right Ammo counter + heat gauge + LOW AMMO / NO AMMO prompts
    /// - Top-Center Match Score / Wave & Boss HP Bar / Kill Feed
    /// - Touch buttons: FIRE (hold), AIM (ADS), SWAP, RELOAD, TACTICAL, PAUSE
    /// - Top-Left Live Radar Minimap
    /// </summary>
    public class CombatHUDController : MonoBehaviour
    {
        public static CombatHUDController Instance { get; private set; }

        private GameObject _hudRoot;
        private LiveRadarMinimap _radar;

        // Health & Vignette
        private Image _healthFill;
        private Image _shieldFill;
        private Text _healthText;
        private Image _damageVignette;
        private Image _flashOverlay;
        private float _vignetteAlpha;
        private float _flashAlpha;

        // Ammo & Weapon
        private Text _ammoText;
        private Text _weaponNameText;
        private Text _ammoWarningText;
        private Image _heatFill;
        private Text _tacticalText;

        // Reticle & Hitmarker
        private RectTransform _reticleTop, _reticleBottom, _reticleLeft, _reticleRight;
        private Image _hitMarkerImage;
        private float _hitMarkerTimer;
        private GameObject _adsScopeRing;

        // Match & Boss
        private Text _matchStatusText;
        private Text _killFeedText;
        private GameObject _bossBarRoot;
        private Image _bossBarFill;
        private Text _bossNameText;
        private readonly Queue<string> _killFeedLines = new Queue<string>();

        private Font _font;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void BuildHUD(Transform canvasRoot)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _hudRoot = new GameObject("CombatHUDRoot", typeof(RectTransform));
            _hudRoot.transform.SetParent(canvasRoot, false);
            var rootRect = _hudRoot.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            // Vignette & Flashbang overlays (bottom-most HUD layers)
            _damageVignette = CreateOverlay(_hudRoot.transform, "DamageVignette", new Color(0.85f, 0.05f, 0.08f, 0f));
            _flashOverlay = CreateOverlay(_hudRoot.transform, "FlashbangOverlay", new Color(1f, 1f, 1f, 0f));

            // Radar Minimap (Top-Left)
            var radarGo = new GameObject("RadarController");
            radarGo.transform.SetParent(_hudRoot.transform, false);
            _radar = radarGo.AddComponent<LiveRadarMinimap>();
            _radar.BuildUI(_hudRoot.transform);

            BuildHealthPanel();
            BuildAmmoPanel();
            BuildMatchAndBossHeader();
            BuildCenterReticle();
            BuildTouchControls();

            SubscribeEvents();
            SetHUDVisible(false);
        }

        public void SetHUDVisible(bool visible)
        {
            if (_hudRoot != null) _hudRoot.SetActive(visible);
        }

        public void TriggerDamageVignette(float intensity = 0.65f)
        {
            _vignetteAlpha = Mathf.Max(_vignetteAlpha, Mathf.Clamp01(intensity));
        }

        public void TriggerFlashbang(float intensity)
        {
            _flashAlpha = Mathf.Max(_flashAlpha, Mathf.Clamp01(intensity));
        }

        public void PushKillFeed(string line)
        {
            _killFeedLines.Enqueue(line);
            while (_killFeedLines.Count > 4) _killFeedLines.Dequeue();
            if (_killFeedText != null) _killFeedText.text = string.Join("\n", _killFeedLines);
        }

        private void Update()
        {
            if (_hudRoot == null || !_hudRoot.activeSelf) return;

            UpdateHealthAndOverlays();
            UpdateWeaponAndAmmo();
            UpdateReticleAndADS();
            UpdateMatchStatusAndBoss();
        }

        private void SubscribeEvents()
        {
            if (FirstPersonWeaponController.Instance != null)
            {
                FirstPersonWeaponController.Instance.OnHitMarker += isHead =>
                {
                    _hitMarkerTimer = 0.16f;
                    if (_hitMarkerImage != null)
                    {
                        _hitMarkerImage.color = isHead ? new Color(1f, 0.85f, 0.15f, 1f) : Color.white;
                    }
                };
            }

            if (WaveDefenseManager.Instance != null)
            {
                WaveDefenseManager.Instance.OnWaveStarted += (w, boss) =>
                    PushKillFeed(boss ? $"WARNING: BOSS WAVE {w}!" : $"WAVE {w} INCOMING");
                WaveDefenseManager.Instance.OnSoloDamaged += _ => TriggerDamageVignette(0.6f);
            }

            if (NetworkMatchManager.Instance != null)
            {
                NetworkMatchManager.Instance.OnKillFeedEvent += PushKillFeed;
            }
        }

        private void UpdateHealthAndOverlays()
        {
            float hp = NetworkPlayerAvatar.DefaultMaxHealth;
            float shield = 0f;

            if (NetworkMatchManager.Instance != null && NetworkMatchManager.Instance.CurrentMode == GameMode.SoloPvE)
            {
                if (WaveDefenseManager.Instance != null)
                {
                    hp = WaveDefenseManager.Instance.SoloHealth;
                    shield = WaveDefenseManager.Instance.SoloShield;
                }
            }
            else if (NetworkPlayerAvatar.LocalPlayer != null)
            {
                hp = NetworkPlayerAvatar.LocalPlayer.Health.Value;
                shield = NetworkPlayerAvatar.LocalPlayer.Shield.Value;
            }

            float hpRatio = Mathf.Clamp01(hp / NetworkPlayerAvatar.DefaultMaxHealth);
            _healthFill.fillAmount = hpRatio;
            _healthFill.color = hpRatio < 0.25f ? new Color(1f, 0.2f, 0.2f) : new Color(0.18f, 0.95f, 0.45f);
            _shieldFill.fillAmount = Mathf.Clamp01(shield / NetworkPlayerAvatar.DefaultMaxShield);
            _healthText.text = shield > 0 ? $"HP {Mathf.CeilToInt(hp)}  +{Mathf.CeilToInt(shield)} SHD" : $"HP {Mathf.CeilToInt(hp)} / 500";

            float lowHpFloor = hpRatio < 0.25f ? 0.35f : 0f;
            _vignetteAlpha = Mathf.MoveTowards(_vignetteAlpha, lowHpFloor, Time.deltaTime * 0.9f);
            _damageVignette.color = new Color(0.85f, 0.05f, 0.08f, _vignetteAlpha * 0.55f);

            _flashAlpha = Mathf.MoveTowards(_flashAlpha, 0f, Time.deltaTime * 0.42f);
            _flashOverlay.color = new Color(1f, 1f, 1f, _flashAlpha);
        }

        private void UpdateWeaponAndAmmo()
        {
            var wc = FirstPersonWeaponController.Instance;
            if (wc == null || wc.ActiveWeapon == null) return;

            _weaponNameText.text = wc.ActiveWeapon.DisplayName;
            _ammoText.text = wc.IsReloading ? "RELOADING..." : $"{wc.CurrentMag} / {wc.CurrentReserve}";
            _heatFill.fillAmount = wc.Heat01;

            if (wc.CurrentMag <= 0)
            {
                _ammoWarningText.text = "NO AMMO - RELOAD!";
                _ammoWarningText.color = new Color(1f, 0.25f, 0.25f, Mathf.PingPong(Time.time * 4f, 1f));
            }
            else if (wc.CurrentMag <= Mathf.CeilToInt(wc.ActiveStats.MagazineSize * 0.25f))
            {
                _ammoWarningText.text = "LOW AMMO";
                _ammoWarningText.color = new Color(1f, 0.78f, 0.15f, 1f);
            }
            else
            {
                _ammoWarningText.text = "";
            }

            if (TacticalGearController.Instance != null)
            {
                var tg = TacticalGearController.Instance;
                _tacticalText.text = $"TAC ({tg.ChargesRemaining})";
            }
        }

        private void UpdateReticleAndADS()
        {
            var wc = FirstPersonWeaponController.Instance;
            float spreadPx = wc != null ? Mathf.Clamp(12f + wc.CurrentSpreadDegrees * 18f, 8f, 70f) : 14f;

            _reticleTop.anchoredPosition = new Vector2(0f, spreadPx);
            _reticleBottom.anchoredPosition = new Vector2(0f, -spreadPx);
            _reticleLeft.anchoredPosition = new Vector2(-spreadPx, 0f);
            _reticleRight.anchoredPosition = new Vector2(spreadPx, 0f);

            if (_adsScopeRing != null && wc != null)
            {
                _adsScopeRing.SetActive(wc.IsADS);
            }

            if (_hitMarkerTimer > 0f)
            {
                _hitMarkerTimer -= Time.deltaTime;
                _hitMarkerImage.enabled = true;
            }
            else
            {
                _hitMarkerImage.enabled = false;
            }
        }

        private void UpdateMatchStatusAndBoss()
        {
            var mm = NetworkMatchManager.Instance;
            if (mm == null) return;

            if (mm.CurrentMode == GameMode.SoloPvE && WaveDefenseManager.Instance != null)
            {
                var wd = WaveDefenseManager.Instance;
                _matchStatusText.text = $"WAVE {wd.CurrentWave} / 100   |   DRONES LEFT: {wd.DronesRemaining}   |   KILLS: {wd.SoloEliminations}";
                if (wd.ActiveBoss != null && wd.ActiveBoss.IsAlive)
                {
                    _bossBarRoot.SetActive(true);
                    _bossNameText.text = wd.ActiveBoss.DisplayName;
                    _bossBarFill.fillAmount = Mathf.Clamp01(wd.ActiveBoss.CurrentHP / wd.ActiveBoss.MaxHP);
                }
                else
                {
                    _bossBarRoot.SetActive(false);
                }
            }
            else
            {
                _bossBarRoot.SetActive(false);
                int sec = Mathf.CeilToInt(mm.TimeRemainingSeconds.Value);
                string clock = $"{sec / 60:00}:{sec % 60:00}";
                if (mm.CurrentMode == GameMode.Teams3v3)
                {
                    _matchStatusText.text = $"COBALT {mm.CobaltScore.Value}  -  {clock}  -  {mm.CrimsonScore.Value} CRIMSON";
                }
                else
                {
                    int myKills = NetworkPlayerAvatar.LocalPlayer != null ? NetworkPlayerAvatar.LocalPlayer.Eliminations.Value : 0;
                    _matchStatusText.text = $"FREE FOR ALL   |   {clock}   |   YOUR ELIMS: {myKills}";
                }
            }
        }

        private void BuildHealthPanel()
        {
            var panel = CreateBox(_hudRoot.transform, "HealthPanel", new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 28f), new Vector2(270f, 64f), new Color(0.05f, 0.08f, 0.12f, 0.78f));

            _healthFill = CreateBar(panel.transform, "HealthFill", new Vector2(10f, 28f), new Vector2(250f, 18f), Color.green);
            _shieldFill = CreateBar(panel.transform, "ShieldFill", new Vector2(10f, 48f), new Vector2(250f, 8f), new Color(0.2f, 0.8f, 1f));
            _healthText = CreateText(panel.transform, "HP 500 / 500", 15, TextAnchor.MiddleLeft,
                new Vector2(10f, 4f), new Vector2(250f, 22f), Color.white);
        }

        private void BuildAmmoPanel()
        {
            var panel = CreateBox(_hudRoot.transform, "AmmoPanel", new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -22f), new Vector2(250f, 92f), new Color(0.05f, 0.08f, 0.12f, 0.78f));

            _weaponNameText = CreateText(panel.transform, "VECTOR-X SMG", 14, TextAnchor.UpperRight,
                new Vector2(-12f, -6f), new Vector2(226f, 22f), new Color(0.45f, 0.9f, 1f), true);
            _ammoText = CreateText(panel.transform, "32 / 160", 26, TextAnchor.MiddleRight,
                new Vector2(-12f, -28f), new Vector2(226f, 36f), Color.white, true);
            _heatFill = CreateBar(panel.transform, "HeatFill", new Vector2(12f, 22f), new Vector2(226f, 6f), new Color(1f, 0.4f, 0.1f));
            _ammoWarningText = CreateText(panel.transform, "", 13, TextAnchor.LowerRight,
                new Vector2(-12f, 4f), new Vector2(226f, 18f), Color.yellow, true);
        }

        private void BuildMatchAndBossHeader()
        {
            var topBar = CreateBox(_hudRoot.transform, "MatchTopBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(460f, 38f), new Color(0.04f, 0.07f, 0.12f, 0.8f));
            _matchStatusText = CreateText(topBar.transform, "LASERGRID AR", 15, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(450f, 34f), Color.white);

            _bossBarRoot = CreateBox(_hudRoot.transform, "BossBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -64f), new Vector2(420f, 34f), new Color(0.16f, 0.03f, 0.08f, 0.86f));
            _bossBarFill = CreateBar(_bossBarRoot.transform, "BossFill", new Vector2(8f, 6f), new Vector2(404f, 10f), new Color(1f, 0.2f, 0.45f));
            _bossNameText = CreateText(_bossBarRoot.transform, "BOSS", 13, TextAnchor.UpperCenter,
                new Vector2(0f, -2f), new Vector2(400f, 18f), Color.white);
            _bossBarRoot.SetActive(false);

            var kfGo = new GameObject("KillFeed", typeof(RectTransform), typeof(Text));
            kfGo.transform.SetParent(_hudRoot.transform, false);
            var kfRect = kfGo.GetComponent<RectTransform>();
            kfRect.anchorMin = new Vector2(1f, 1f);
            kfRect.anchorMax = new Vector2(1f, 1f);
            kfRect.pivot = new Vector2(1f, 1f);
            kfRect.anchoredPosition = new Vector2(-24f, -125f);
            kfRect.sizeDelta = new Vector2(300f, 95f);
            _killFeedText = kfGo.GetComponent<Text>();
            _killFeedText.font = _font;
            _killFeedText.fontSize = 13;
            _killFeedText.alignment = TextAnchor.UpperRight;
            _killFeedText.color = new Color(0.92f, 0.96f, 1f);
        }

        private void BuildCenterReticle()
        {
            var center = new GameObject("ReticleRoot", typeof(RectTransform));
            center.transform.SetParent(_hudRoot.transform, false);
            var r = center.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.5f, 0.5f);
            r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(160f, 160f);

            _reticleTop = CreateTick(center.transform, new Vector2(2f, 12f), new Vector2(0f, 16f));
            _reticleBottom = CreateTick(center.transform, new Vector2(2f, 12f), new Vector2(0f, -16f));
            _reticleLeft = CreateTick(center.transform, new Vector2(12f, 2f), new Vector2(-16f, 0f));
            _reticleRight = CreateTick(center.transform, new Vector2(12f, 2f), new Vector2(16f, 0f));

            var hmGo = new GameObject("HitMarker", typeof(RectTransform), typeof(Image));
            hmGo.transform.SetParent(center.transform, false);
            hmGo.GetComponent<RectTransform>().sizeDelta = new Vector2(34f, 34f);
            _hitMarkerImage = hmGo.GetComponent<Image>();
            _hitMarkerImage.color = Color.white;
            hmGo.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            _hitMarkerImage.enabled = false;

            _adsScopeRing = CreateBox(center.transform, "ADSScopeReticle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(220f, 220f), new Color(0f, 0.9f, 1f, 0.14f));
            _adsScopeRing.SetActive(false);
        }

        private void BuildTouchControls()
        {
            // FIRE Button (Hold-to-fire)
            var fireBtn = CreateTouchButton("FIRE", new Vector2(-36f, 36f), new Vector2(118f, 118f), new Color(0.95f, 0.22f, 0.26f, 0.85f), null);
            var trigger = fireBtn.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(_ => FirstPersonWeaponController.Instance?.SetFireHeld(true));
            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ => FirstPersonWeaponController.Instance?.SetFireHeld(false));
            trigger.triggers.Add(down);
            trigger.triggers.Add(up);

            // AIM (ADS)
            CreateTouchButton("AIM", new Vector2(-172f, 52f), new Vector2(82f, 82f), new Color(0.12f, 0.65f, 0.95f, 0.82f),
                () => FirstPersonWeaponController.Instance?.ToggleADS());

            // RELOAD
            CreateTouchButton("RELOAD", new Vector2(-172f, 148f), new Vector2(82f, 64f), new Color(0.2f, 0.26f, 0.34f, 0.85f),
                () => FirstPersonWeaponController.Instance?.BeginReload());

            // SWAP
            CreateTouchButton("SWAP", new Vector2(-50f, 170f), new Vector2(88f, 64f), new Color(0.2f, 0.26f, 0.34f, 0.85f),
                () => FirstPersonWeaponController.Instance?.SwapWeapon());

            // TACTICAL
            var tacGo = CreateTouchButton("TAC (2)", new Vector2(-270f, 44f), new Vector2(84f, 72f), new Color(0.85f, 0.55f, 0.12f, 0.85f),
                () => TacticalGearController.Instance?.TryUseTactical());
            _tacticalText = tacGo.GetComponentInChildren<Text>();

            // EXIT / PAUSE
            var pauseGo = new GameObject("ExitMatchBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            pauseGo.transform.SetParent(_hudRoot.transform, false);
            var pr = pauseGo.GetComponent<RectTransform>();
            pr.anchorMin = new Vector2(0.5f, 1f);
            pr.anchorMax = new Vector2(0.5f, 1f);
            pr.anchoredPosition = new Vector2(260f, -18f);
            pr.sizeDelta = new Vector2(76f, 34f);
            pauseGo.GetComponent<Image>().color = new Color(0.25f, 0.12f, 0.15f, 0.85f);
            CreateText(pauseGo.transform, "LEAVE", 13, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(74f, 32f), Color.white);
            pauseGo.GetComponent<Button>().onClick.AddListener(() =>
            {
                WaveDefenseManager.Instance?.StopSoloRun();
                if (NetworkMatchManager.Instance != null && NetworkMatchManager.Instance.IsServer)
                    NetworkMatchManager.Instance.EndMatchServer();
                else
                    MainMenuAndMetaUI.Instance?.ReturnToMainMenu();
            });
        }

        private GameObject CreateTouchButton(string label, Vector2 anchoredBottomRight, Vector2 size, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject($"Btn_{label}", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_hudRoot.transform, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(1f, 0f);
            r.anchorMax = new Vector2(1f, 0f);
            r.pivot = new Vector2(1f, 0f);
            r.anchoredPosition = anchoredBottomRight;
            r.sizeDelta = size;
            go.GetComponent<Image>().color = color;

            CreateText(go.transform, label, 16, TextAnchor.MiddleCenter, Vector2.zero, size, Color.white);
            if (onClick != null) go.GetComponent<Button>().onClick.AddListener(onClick);
            return go;
        }

        private Image CreateOverlay(Transform parent, string name, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        private GameObject CreateBox(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = anchorMin;
            r.anchorMax = anchorMax;
            r.pivot = anchorMin;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            go.GetComponent<Image>().color = col;
            return go;
        }

        private Image CreateBar(Transform parent, string name, Vector2 bottomLeftPos, Vector2 size, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.zero;
            r.pivot = Vector2.zero;
            r.anchoredPosition = bottomLeftPos;
            r.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = col;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            return img;
        }

        private Text CreateText(Transform parent, string txt, int size, TextAnchor align, Vector2 pos, Vector2 box, Color col, bool topRight = false)
        {
            var go = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            if (topRight)
            {
                r.anchorMin = new Vector2(1f, 1f);
                r.anchorMax = new Vector2(1f, 1f);
                r.pivot = new Vector2(1f, 1f);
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

        private RectTransform CreateTick(Transform parent, Vector2 size, Vector2 pos)
        {
            var go = new GameObject("Tick", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.sizeDelta = size;
            r.anchoredPosition = pos;
            go.GetComponent<Image>().color = new Color(0.2f, 0.98f, 1f, 0.92f);
            return r;
        }
    }
}
