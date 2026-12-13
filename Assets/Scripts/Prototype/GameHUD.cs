using UnityEngine;
using UnityEngine.UI;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// 프로토타입용 uGUI HUD. OS의 맑은 고딕 폰트를 동적으로 로드해 한글이 깨지지 않도록 구성한다.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        private Font _koreanFont;
        private Text _topStatusText;
        private Text _bannerText;
        private Text _lootPromptText;
        private Text _playerStatusText;
        private Text _controlsText;
        private Text _killFeedText;
        private Text _hitmarkerText;
        private GameObject _crosshair;
        private GameObject _gameOverPanel;
        private Text _gameOverTitleText;
        private Text _gameOverDetailText;

        private void Start()
        {
            _koreanFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Gulim", "Arial" }, 24);
            if (_koreanFont == null)
            {
                _koreanFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            BuildCanvas();
        }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("PrototypeHUDCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // 1. 상단 상태 바
            var topPanel = CreatePanel(canvasGo.transform, "TopPanel",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(760f, 62f),
                new Color(0.06f, 0.08f, 0.12f, 0.78f));
            _topStatusText = CreateText(topPanel.transform, "TopStatus", 28, TextAnchor.MiddleCenter, Color.white);

            // 2. 중앙 배너 알림
            var bannerPanel = CreatePanel(canvasGo.transform, "BannerPanel",
                new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.82f), Vector2.zero, new Vector2(960f, 56f),
                new Color(0.95f, 0.52f, 0.12f, 0.88f));
            _bannerText = CreateText(bannerPanel.transform, "BannerText", 28, TextAnchor.MiddleCenter, Color.white);
            bannerPanel.SetActive(false);

            // 3. 중앙 크로스헤어
            _crosshair = new GameObject("Crosshair");
            _crosshair.transform.SetParent(canvasGo.transform, false);
            var chText = _crosshair.AddComponent<Text>();
            chText.font = _koreanFont;
            chText.fontSize = 30;
            chText.alignment = TextAnchor.MiddleCenter;
            chText.color = new Color(1f, 1f, 1f, 0.85f);
            chText.text = "+";
            var chRect = chText.rectTransform;
            chRect.anchorMin = chRect.anchorMax = new Vector2(0.5f, 0.5f);
            chRect.sizeDelta = new Vector2(40f, 40f);

            // 3-2. 적중 히트마커 (X)
            var hmGo = new GameObject("Hitmarker");
            hmGo.transform.SetParent(canvasGo.transform, false);
            _hitmarkerText = hmGo.AddComponent<Text>();
            _hitmarkerText.font = _koreanFont;
            _hitmarkerText.fontSize = 36;
            _hitmarkerText.alignment = TextAnchor.MiddleCenter;
            _hitmarkerText.color = new Color(1f, 0.25f, 0.2f, 0.95f);
            _hitmarkerText.text = "X";
            var hmRect = _hitmarkerText.rectTransform;
            hmRect.anchorMin = hmRect.anchorMax = new Vector2(0.5f, 0.5f);
            hmRect.sizeDelta = new Vector2(50f, 50f);
            hmGo.SetActive(false);

            // 3-3. 우측 상단 킬 로그
            var kfPanel = CreatePanel(canvasGo.transform, "KillFeedPanel",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-210f, -110f), new Vector2(390f, 140f),
                new Color(0.05f, 0.06f, 0.09f, 0.52f));
            _killFeedText = CreateText(kfPanel.transform, "KillFeedText", 19, TextAnchor.UpperRight, new Color(1f, 0.95f, 0.85f));
            _killFeedText.rectTransform.offsetMin = new Vector2(12f, 10f);
            _killFeedText.rectTransform.offsetMax = new Vector2(-12f, -10f);
            kfPanel.SetActive(false);

            // 4. 시체 파밍 프롬프트 (중앙 하단)
            var lootPanel = CreatePanel(canvasGo.transform, "LootPrompt",
                new Vector2(0.5f, 0.32f), new Vector2(0.5f, 0.32f), Vector2.zero, new Vector2(460f, 54f),
                new Color(0.1f, 0.65f, 0.35f, 0.9f));
            _lootPromptText = CreateText(lootPanel.transform, "LootText", 26, TextAnchor.MiddleCenter, Color.white);
            lootPanel.SetActive(false);

            // 5. 좌측 하단 플레이어 상태 (HP, 파츠, 현재 액션)
            var statusPanel = CreatePanel(canvasGo.transform, "PlayerStatusPanel",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(230f, 95f), new Vector2(420f, 150f),
                new Color(0.06f, 0.08f, 0.12f, 0.78f));
            _playerStatusText = CreateText(statusPanel.transform, "PlayerStatus", 22, TextAnchor.MiddleLeft, Color.white);
            _playerStatusText.rectTransform.offsetMin = new Vector2(18f, 10f);
            _playerStatusText.rectTransform.offsetMax = new Vector2(-18f, -10f);

            // 6. 우측 하단 조작 가이드
            var controlsPanel = CreatePanel(canvasGo.transform, "ControlsPanel",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-240f, 80f), new Vector2(440f, 120f),
                new Color(0.06f, 0.08f, 0.12f, 0.68f));
            _controlsText = CreateText(controlsPanel.transform, "ControlsText", 19, TextAnchor.MiddleLeft, new Color(0.9f, 0.92f, 0.96f));
            _controlsText.rectTransform.offsetMin = new Vector2(16f, 8f);
            _controlsText.rectTransform.offsetMax = new Vector2(-16f, -8f);
            _controlsText.text = "WASD: 이동 (팔만 있으면 점프 이동)  |  Space: 점프\n좌클릭: 펀치 / 총격(팔)  |  우클릭: 발차기(다리)\nE: 앞 시체에서 없는 부위 파밍  |  ESC: 커서";

            // 7. 게임 오버 오버레이
            _gameOverPanel = CreatePanel(canvasGo.transform, "GameOverPanel",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 280f),
                new Color(0.05f, 0.06f, 0.09f, 0.92f));

            _gameOverTitleText = CreateText(_gameOverPanel.transform, "Title", 44, TextAnchor.UpperCenter, new Color(1f, 0.85f, 0.25f));
            _gameOverTitleText.rectTransform.offsetMin = new Vector2(20f, 130f);
            _gameOverTitleText.rectTransform.offsetMax = new Vector2(-20f, -35f);

            _gameOverDetailText = CreateText(_gameOverPanel.transform, "Detail", 26, TextAnchor.MiddleCenter, Color.white);
            _gameOverDetailText.rectTransform.offsetMin = new Vector2(20f, 35f);
            _gameOverDetailText.rectTransform.offsetMax = new Vector2(-20f, -100f);

            _gameOverPanel.SetActive(false);
        }

        private GameObject CreatePanel(Transform parent, string panelName, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos, Vector2 size, Color bgColor)
        {
            var go = new GameObject(panelName);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = bgColor;

            var rect = img.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            return go;
        }

        private Text CreateText(Transform parent, string textName, int fontSize, TextAnchor align, Color color)
        {
            var go = new GameObject(textName);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = _koreanFont;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;

            var rect = txt.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return txt;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || _topStatusText == null) return;

            int alive = gm.GetAliveCount();
            int total = gm.Fighters.Count;

            string phaseLabel = gm.CurrentPhase switch
            {
                GamePhase.Waiting => $"대기 중 ({Mathf.CeilToInt(gm.PhaseTimeRemaining)}초)",
                GamePhase.Scavenge => $"1페이즈: 파츠 쟁탈전  |  남은 시간 {Mathf.CeilToInt(gm.PhaseTimeRemaining)}초",
                GamePhase.Transition => $"1차 컷오프 완료! 웨어하우스 진입 중 ({Mathf.CeilToInt(gm.PhaseTimeRemaining)}초)",
                GamePhase.Gunfight => $"2페이즈: 웨어하우스 총싸움  |  자기장 {Mathf.RoundToInt(gm.SafeZone.CurrentRadius)}m",
                GamePhase.GameOver => "경기 종료",
                _ => ""
            };
            _topStatusText.text = $"{phaseLabel}   |   생존 {alive}/{total}";

            // 히트마커 및 킬 로그 갱신
            if (JuiceManager.Instance != null)
            {
                bool showHm = JuiceManager.Instance.HitmarkerTimer > 0f;
                _hitmarkerText.gameObject.SetActive(showHm);
                if (showHm)
                {
                    _hitmarkerText.color = JuiceManager.Instance.HitmarkerIsKill
                        ? new Color(1f, 0.2f, 0.15f, 1f)
                        : new Color(1f, 0.95f, 0.35f, 0.95f);
                }

                var feed = JuiceManager.Instance.KillFeed;
                bool hasFeed = feed.Count > 0;
                _killFeedText.transform.parent.gameObject.SetActive(hasFeed);
                if (hasFeed)
                {
                    _killFeedText.text = string.Join("\n", feed);
                }
            }

            // 배너
            bool showBanner = !string.IsNullOrEmpty(gm.BannerMessage);
            _bannerText.transform.parent.gameObject.SetActive(showBanner);
            if (showBanner) _bannerText.text = gm.BannerMessage;

            // 플레이어 상태 & 시체 파밍 프롬프트
            var player = gm.PlayerFighter;
            if (player != null && player.IsAlive)
            {
                string armsStr = player.HasArms ? "장착됨" : "없음";
                string legsStr = player.HasLegs ? "장착됨" : "없음";

                string modeTip;
                if (gm.CurrentPhase == GamePhase.Gunfight)
                {
                    if (player.HasArms && player.HasLegs) modeTip = "완전체: 달리기 + 총격";
                    else if (player.HasArms) modeTip = "팔만 있음: 점프 이동 + 총격";
                    else if (player.HasLegs) modeTip = "다리만 있음: 달리기 + 발차기!";
                    else modeTip = "파츠 없음";
                }
                else
                {
                    if (player.HasArms && player.HasLegs) modeTip = "완전체: 달리기 + 근접 강탈";
                    else if (player.HasArms) modeTip = "팔만 있음: 점프 이동 + 펀치 강탈";
                    else if (player.HasLegs) modeTip = "다리만 있음: 달리기 + 발차기 강탈";
                    else modeTip = "파츠 없음: 빨리 파츠를 찾으세요!";
                }

                string zoneWarn = gm.SafeZone != null && gm.SafeZone.IsOutside(player.transform.position)
                    ? "  [자기장 밖!]"
                    : "";

                _playerStatusText.text =
                    $"HP: {Mathf.CeilToInt(player.CurrentHp)} / {Mathf.RoundToInt(player.maxHp)}{zoneWarn}\n" +
                    $"팔: {armsStr}   |   다리: {legsStr}\n" +
                    $"상태: {modeTip}";

                var corpse = player.FindLootableCorpseAhead();
                bool canLoot = corpse != null;
                _lootPromptText.transform.parent.gameObject.SetActive(canLoot);
                if (canLoot)
                {
                    _lootPromptText.text = corpse.GetLootPromptFor(player);
                }
            }
            else
            {
                _lootPromptText.transform.parent.gameObject.SetActive(false);
            }

            // 게임 오버 패널
            bool isOver = gm.CurrentPhase == GamePhase.GameOver;
            _gameOverPanel.SetActive(isOver);
            _crosshair.SetActive(!isOver);
            if (isOver)
            {
                _gameOverTitleText.text = gm.GameOverTitle;
                _gameOverDetailText.text = $"{gm.GameOverDetail}\n\n[R] 키를 눌러 다시 시작";
            }
        }
    }
}
