using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// 2페이즈 배틀로얄 프로토타입 전체 흐름 관리.
    /// Waiting(3초) -> Scavenge(45초, 파츠 쟁탈) -> 1차 컷오프 -> Gunfight(총싸움/발차기/시체 파밍) -> GameOver
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Match Settings")]
        public int botCount = 9;
        public float waitingDuration = 3f;
        public float scavengeDuration = 28f;
        public float transitionDuration = 2.2f;
        public int initialArmsPickups = 4;
        public int initialLegsPickups = 4;
        public float arenaRadius = 24f;

        [Header("Phase Arenas")]
        public GameObject scavengeArenaRoot;
        public GameObject warehouseArenaRoot;
        public Transform[] warehouseSpawnPoints;

        public GamePhase CurrentPhase { get; private set; } = GamePhase.Waiting;
        public float PhaseTimeRemaining { get; private set; }
        public FighterCharacter PlayerFighter { get; private set; }
        public List<FighterCharacter> Fighters { get; } = new List<FighterCharacter>();
        public List<CorpseLoot> Corpses { get; } = new List<CorpseLoot>();
        public SafeZone SafeZone { get; private set; }

        public string BannerMessage { get; private set; } = string.Empty;
        public string GameOverTitle { get; private set; } = string.Empty;
        public string GameOverDetail { get; private set; } = string.Empty;

        private float _bannerEndTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            SafeZone = FindFirstObjectByType<SafeZone>();
            if (SafeZone == null)
            {
                var zoneGo = new GameObject("SafeZone");
                SafeZone = zoneGo.AddComponent<SafeZone>();
            }

            StartMatch();
        }

        public void StartMatch()
        {
            Fighters.Clear();
            Corpses.Clear();
            SafeZone.ResetZone();

            // 1페이즈 맵 활성화, 2페이즈 웨어하우스 맵 비활성화
            if (scavengeArenaRoot != null) scavengeArenaRoot.SetActive(true);
            if (warehouseArenaRoot != null) warehouseArenaRoot.SetActive(false);

            SpawnFighters();
            SpawnInitialParts();

            CurrentPhase = GamePhase.Waiting;
            PhaseTimeRemaining = waitingDuration;
            ShowBanner("곧 시작! 팔과 다리를 찾아 살아남으세요!", 3f);
        }

        private void SpawnFighters()
        {
            int total = botCount + 1;
            float ringRadius = 4.2f;

            // 플레이어 스폰 (중앙 원형 배치 중 0번)
            Vector3 playerPos = new Vector3(0f, 0.5f, -ringRadius);
            PlayerFighter = CreateFighter("나 (Player)", true, playerPos, new Color(0.2f, 0.85f, 0.45f));

            // 카메라 연결
            var cam = Camera.main;
            if (cam != null)
            {
                var pc = PlayerFighter.gameObject.AddComponent<PlayerController>();
                pc.SetCamera(cam);
            }

            // AI 봇 스폰
            Color[] botPalette =
            {
                new Color(0.9f, 0.3f, 0.3f),
                new Color(0.35f, 0.55f, 0.95f),
                new Color(0.95f, 0.75f, 0.2f),
                new Color(0.8f, 0.35f, 0.85f),
                new Color(0.25f, 0.8f, 0.75f),
                new Color(0.95f, 0.5f, 0.25f)
            };

            for (int i = 0; i < botCount; i++)
            {
                float angle = ((i + 1) / (float)total) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Sin(angle) * ringRadius, 0.5f, -Mathf.Cos(angle) * ringRadius);
                Color col = botPalette[i % botPalette.Length];
                var bot = CreateFighter($"봇 #{i + 1}", false, pos, col);
                bot.gameObject.AddComponent<BotAIController>();
            }
        }

        private FighterCharacter CreateFighter(string fighterName, bool isPlayer, Vector3 position, Color color)
        {
            var go = new GameObject(fighterName);
            go.transform.position = position;
            go.transform.LookAt(Vector3.zero);

            var fighter = go.AddComponent<FighterCharacter>();
            fighter.Initialize(fighterName, isPlayer, color);
            Fighters.Add(fighter);
            return fighter;
        }

        private void SpawnInitialParts()
        {
            // 시작 2~3초 안에 쟁탈전이 일어나도록 중앙 근처에도 가깝게 배치
            for (int i = 0; i < initialArmsPickups; i++)
            {
                float minR = i < 2 ? 5.5f : 10f;
                float maxR = i < 2 ? 11f : arenaRadius - 2f;
                PartPickup.Spawn(PartType.Arms, GetRandomArenaPoint(minR, maxR));
            }

            for (int i = 0; i < initialLegsPickups; i++)
            {
                float minR = i < 2 ? 5.5f : 10f;
                float maxR = i < 2 ? 11f : arenaRadius - 2f;
                PartPickup.Spawn(PartType.Legs, GetRandomArenaPoint(minR, maxR));
            }
        }

        private Vector3 GetRandomArenaPoint(float minRadius, float maxRadius)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(minRadius, maxRadius);
                Vector3 candidate = new Vector3(Mathf.Cos(angle) * radius, 0.8f, Mathf.Sin(angle) * radius);

                // 장애물과 겹치지 않는지 체크
                if (!Physics.CheckSphere(candidate + Vector3.up * 0.5f, 1.2f))
                {
                    return candidate;
                }
            }
            return new Vector3(Random.Range(-15f, 15f), 0.8f, Random.Range(-15f, 15f));
        }

        private void Update()
        {
            // 플레이어 오브젝트가 사망으로 비활성화되어도 R키로 항상 재시작 가능하도록 GameManager에서 처리
            if (CurrentPhase == GamePhase.GameOver &&
                Keyboard.current != null &&
                Keyboard.current.rKey.wasPressedThisFrame)
            {
                RestartMatch();
                return;
            }

            if (Time.time > _bannerEndTime && !string.IsNullOrEmpty(BannerMessage))
            {
                BannerMessage = string.Empty;
            }

            if (CurrentPhase == GamePhase.Waiting)
            {
                PhaseTimeRemaining -= Time.deltaTime;
                if (PhaseTimeRemaining <= 0f)
                {
                    BeginScavengePhase();
                }
            }
            else if (CurrentPhase == GamePhase.Scavenge)
            {
                PhaseTimeRemaining -= Time.deltaTime;
                if (PhaseTimeRemaining <= 0f)
                {
                    ExecuteCutoffAndStartTransition();
                }
            }
            else if (CurrentPhase == GamePhase.Transition)
            {
                PhaseTimeRemaining -= Time.deltaTime;
                if (PhaseTimeRemaining <= 0f)
                {
                    BeginWarehouseGunfight();
                }
            }
        }

        private void BeginScavengePhase()
        {
            CurrentPhase = GamePhase.Scavenge;
            PhaseTimeRemaining = scavengeDuration;
            ShowBanner("1페이즈 시작! 팔/다리를 파밍하거나 뺏으세요!", 3.0f);
        }

        private void ExecuteCutoffAndStartTransition()
        {
            int eliminatedCount = 0;

            for (int i = 0; i < Fighters.Count; i++)
            {
                var f = Fighters[i];
                if (f == null || !f.IsAlive) continue;

                if (!f.HasAnyPart)
                {
                    f.EliminateNoParts();
                    eliminatedCount++;
                }
            }

            if (CurrentPhase == GamePhase.GameOver) return;

            CurrentPhase = GamePhase.Transition;
            PhaseTimeRemaining = transitionDuration;
            ShowBanner($"1차 컷오프 ({eliminatedCount}명 탈락)! 생존자 {GetAliveCount()}명 — 웨어하우스로 이동!", transitionDuration);
            CheckWinCondition();
        }

        private void BeginWarehouseGunfight()
        {
            if (CurrentPhase == GamePhase.GameOver) return;

            CurrentPhase = GamePhase.Gunfight;
            PhaseTimeRemaining = 0f;

            // 1페이즈 바닥 파츠 및 시체 정리 후 2페이즈 웨어하우스 맵으로 전환
            SwitchToWarehouseArena();

            // 생존자들에게 2페이즈 장비(팔이 있으면 총) 갱신 및 웨어하우스 스폰 위치로 이동
            TeleportSurvivorsToWarehouse();

            SafeZone.startRadius = 32f;
            SafeZone.ActivateZone();
            ShowBanner("2페이즈: 웨어하우스 총싸움 시작! (시체 파밍 가능)", 3.0f);
            CheckWinCondition();
        }

        private void SwitchToWarehouseArena()
        {
            var leftoverPickups = FindObjectsByType<PartPickup>(FindObjectsSortMode.None);
            for (int i = 0; i < leftoverPickups.Length; i++)
            {
                if (leftoverPickups[i] != null) Destroy(leftoverPickups[i].gameObject);
            }

            for (int i = Corpses.Count - 1; i >= 0; i--)
            {
                if (Corpses[i] != null) Destroy(Corpses[i].gameObject);
            }
            Corpses.Clear();

            if (scavengeArenaRoot != null) scavengeArenaRoot.SetActive(false);
            if (warehouseArenaRoot != null) warehouseArenaRoot.SetActive(true);
        }

        private void TeleportSurvivorsToWarehouse()
        {
            var aliveList = new List<FighterCharacter>();
            for (int i = 0; i < Fighters.Count; i++)
            {
                if (Fighters[i] != null && Fighters[i].IsAlive)
                {
                    aliveList.Add(Fighters[i]);
                }
            }

            // 스폰 포인트 셔플
            var indices = new List<int>();
            int spawnCount = warehouseSpawnPoints != null ? warehouseSpawnPoints.Length : 0;
            for (int i = 0; i < spawnCount; i++) indices.Add(i);
            for (int i = indices.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (indices[i], indices[j]) = (indices[j], indices[i]);
            }

            for (int i = 0; i < aliveList.Count; i++)
            {
                var f = aliveList[i];
                f.RefreshBodyState();

                if (spawnCount > 0)
                {
                    Transform sp = warehouseSpawnPoints[indices[i % spawnCount]];
                    if (sp != null)
                    {
                        var rb = f.GetComponent<Rigidbody>();
                        if (rb != null) rb.linearVelocity = Vector3.zero;
                        f.transform.position = sp.position;
                        f.transform.LookAt(new Vector3(0f, sp.position.y, 0f));
                    }
                }
            }
        }

        public void OnFighterEliminated(FighterCharacter fighter)
        {
            if (CurrentPhase == GamePhase.GameOver) return;

            if (fighter.isPlayer)
            {
                EndGame(false, "탈락!", $"생존 순위: {GetAliveCount() + 1}위 / {Fighters.Count}명");
                return;
            }

            CheckWinCondition();
        }

        private void CheckWinCondition()
        {
            if (CurrentPhase == GamePhase.GameOver) return;

            int alive = GetAliveCount();
            if (alive <= 1)
            {
                if (PlayerFighter != null && PlayerFighter.IsAlive)
                {
                    EndGame(true, "치킨 디너! 최후의 1인!", "팔·다리 쟁탈전과 총싸움에서 최종 승리했습니다!");
                }
                else
                {
                    EndGame(false, "게임 종료", "생존자가 모두 결정되었습니다.");
                }
            }
        }

        private void EndGame(bool victory, string title, string detail)
        {
            CurrentPhase = GamePhase.GameOver;
            GameOverTitle = title;
            GameOverDetail = detail;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public int GetAliveCount()
        {
            int count = 0;
            for (int i = 0; i < Fighters.Count; i++)
            {
                if (Fighters[i] != null && Fighters[i].IsAlive) count++;
            }
            return count;
        }

        public void RegisterCorpse(CorpseLoot corpse)
        {
            if (!Corpses.Contains(corpse)) Corpses.Add(corpse);
        }

        public void UnregisterCorpse(CorpseLoot corpse)
        {
            Corpses.Remove(corpse);
        }

        public void ShowBanner(string message, float duration = 2.5f)
        {
            BannerMessage = message;
            _bannerEndTime = Time.time + duration;
        }

        public void RestartMatch()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
