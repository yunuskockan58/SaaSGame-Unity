using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.Office;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;
using SysVector3 = System.Numerics.Vector3;
using CoreV2Int = SaaSGame.Core.Vector2Int;
using CoreRect2i = SaaSGame.Core.Rect2i;

namespace SaaSGame.UI
{
    /// <summary>
    /// Top-level playable office controller (0.8.0+) extending Menu079.
    /// Owns camera orbit/walk, build palette (rooms, freeform walls/doors/windows,
    /// floors, stations, equipment, blueprints, bulldoze, undo), live feedback,
    /// office audio, modals (scenario, product launch, events, crisis, bankruptcy),
    /// save slots, and HR/management integration.
    /// </summary>
    public class Menu080 : Menu079
    {
        public static readonly string[][] BuildGroups =
        {
            new[] { "box_room", "free_wall", "free_door", "free_window", "floor_paint" },
            new[] { "station", "parts" },
            new[] { "rack", "ac", "coffee", "sofa", "meeting", "plant", "lamp" },
            new[] { "select", "copy_bp", "place_bp" },
        };

        public const float FounderWalkSpeed = 2.95f;
        public const float FounderWalkAccel = 22.0f;
        public const float FounderTurnRate = 18.0f;
        public const float FounderNavStep = 0.25f;
        public const int MaxBuildUndo = 20;

        public static readonly string[] UndoBuildOps =
        {
            "add_wall", "add_walls", "remove_wall", "remove_walls",
            "set_wall_door", "set_wall_window", "set_floors", "remove_floors", "bulldoze",
        };

        public OfficeCamera Orbit = new OfficeCamera();
        public int Tier = 0;
        public WorkstationMenu Station = new WorkstationMenu();
        public string AreaName = "";
        public Vector2Int AreaStart;
        public bool AreaDrag = false;
        public Dictionary<string, object> AreaReport = new Dictionary<string, object>();
        public Dictionary<string, object> BlueprintClip = new Dictionary<string, object>();
        public string DepotId = "";
        public bool DepotUpgrade = false;
        public Vector2 DragAnchor = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        public bool MovingDrag = false;
        public Camera CreationCam;
        public string LookKey = "none";

        public OfficeCrew Crew;
        public OfficeHud OfficeHudRef = new OfficeHud();
        public QuickInspector Quick = new QuickInspector();
        public int BuildCategory = 0;
        public OfficeManagement ManagementMenu = new OfficeManagement();

        public float PoseTime = 0f;
        public bool GettingUp = false;
        public float CoffeeTime = 0f;
        public float WalkSpeed = 0f;
        public float FounderStepPhase = 0f;
        public int ResumeSpeed = 1;
        public float ToastTime = 0f;
        public string Toast = "";
        public bool RouteRerouted = false;
        public int PlantClientIndex = 0;
        public StudioScene StudioSet;
        public bool Building = false;
        public bool StyleOpen = false;
        private string _lastStyleKey = "__init__";

        public string Tool = "box_room";
        public string SelectedItem = "";
        public string SelectedRoom = "";
        public bool Pinned = false;
        public Dictionary<string, object> Candidate = new Dictionary<string, object>();
        public Vector2Int FirstCorner = new Vector2Int(-1, -1);
        public bool RoomSecondCorner = false;
        public string RoomDoorSide = "north";
        public string FreeWallKind = "server";
        public string FreeWallType = "office_std";
        public string FreeDoorType = "wood";
        private readonly List<Dictionary<string, object>> _buildUndoStack = new List<Dictionary<string, object>>();
        public string LastHoverEdge = "";
        public bool WallDrag = false;
        public Vector3 WallDragStartWorld = InfVec();
        public string WallDragStartEdge = "";
        public bool WallEraseDrag = false;
        public Vector2Int WallEraseStart = new Vector2Int(-1, -1);
        public string WallEraseStartEdge = "";
        public string FloorType = "wood";
        public bool FloorDrag = false;
        public Vector2Int FloorStart = new Vector2Int(-1, -1);
        public bool BoxRoomDrag = false;
        public Vector2Int BoxRoomStart = new Vector2Int(-1, -1);
        public Vector2Int BoxRoomDims = Vector2Int.zero;
        public List<string> BulldozeWalls = new List<string>();
        public List<object> BulldozeFloors = new List<object>();
        public List<string> BulldozeItems = new List<string>();
        public bool BulldozeDrag = false;
        public Vector2Int BulldozeDragStart = new Vector2Int(-1, -1);
        public bool BulldozeDragMoved = false;

        public Vector2Int CursorCell = new Vector2Int(-1, -1);
        public int RotationSlot = 0;
        public string StudioNote = "";
        public List<Vector3> Route = new List<Vector3>();
        public int MotionTicket = 0;
        public Action Arrival;
        public bool SceneWork = false;
        public bool SceneWalk = false;
        public bool HeatmapEnabled = false;
        public string WorkingDesk = "";
        public string ApproachingDesk = "";
        public string SiteKey = "";
        public string InspectedFixture = "";
        public bool InitializingProfile = false;
        public float ViewPitch = -0.11f;
        private Dictionary<string, object> _savedCam = new Dictionary<string, object>();

        public OfficeCourtyard Courtyard;
        public GameObject FoundersCup;
        public LiveFeedback LiveFeedbackRef;
        public OfficeAudio OfficeAudioRef;
        public bool FeedbackLoading = false;

        public string SlotConfirmation = "";
        public int SlotTarget = 0;
        public string SlotNotice = "";
        public float BobPhase = 0f;

        public bool EventHidden = false;
        public string EventSeen = "";
        public bool CrisisDrawerOpen = false;
        private int _insolvencyRecoveredSeen = 0;
        private int _insolvencyResignedSeen = 0;

        private static Vector3 InfVec() => new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        private static bool IsFinite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        private static SysVector3 ToSys(Vector3 v) => new SysVector3(v.x, v.y, v.z);
        private static Vector3 ToUnity(SysVector3 v) => new Vector3(v.X, v.Y, v.Z);
        private static CoreV2Int ToCoreV2i(Vector2Int v) => new CoreV2Int(v.x, v.y);
        private static Vector2Int ToUnityV2i(CoreV2Int v) => new Vector2Int(v.X, v.Y);

        public override Button Btn(string id, string t, Action cb, int x, int y, int w, int h = 42, bool hot = false, Transform p = null)
        {
            var b = base.Btn(id, t, cb, x, y, w, h, hot, p);
            if (Stage == "company") MenuStyle071.WorkspaceButton(b, hot);
            return b;
        }

        public override void CompanyPage()
        {
            ManagementMenu.Draw(this);
        }

        public void LegacyDepartment(RectTransform workspace)
        {
            Put(TabNames()[Area], 24, 22, 390, 46, 29, MenuStyle071.Ink, workspace);
            if (Area == 2)
                Btn("InventoryShortcut", Tx("Depo", "Inventory"), () => ManagementMenu.OpenInventory(this), 730, 23, 180, 42, true, workspace);
            else if (Area == 0)
            {
                if (CanManage()) Btn("Manage", Tx("Yönetici vardiyası", "Management shift"), OpenManagement, 423, 23, 228, 46, true, workspace);
                if (OpenCompany.Eligible(Sim.Phase, Sim.Goal)) Btn("FreeCompany", Tx("Şirketi sürdür", "Continue company"), OpenContinuation, 662, 23, 246, 46, true, workspace);
            }
            DepartmentActions(workspace);
        }

        public override void SetActiveCamera(Camera target)
        {
            base.SetActiveCamera(target);
            if (CreationCam != null) CreationCam.enabled = CreationCam == target;
        }

        public override void OnReady()
        {
            base.OnReady();

            // Hide legacy prototype facade & floor tiles from Main.MakeRoom() (replaced by OfficeCourtyard)
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child.name == "OriginalFacade")
                {
                    child.gameObject.SetActive(false);
                }
                else if (child.GetComponent<MeshRenderer>() != null
                    && Mathf.Abs(child.localPosition.y - (-0.11f)) < 0.01f
                    && Mathf.Abs(child.localScale.x - 0.594f) < 0.01f
                    && Mathf.Abs(child.localScale.y - 0.2f) < 0.01f
                    && Mathf.Abs(child.localScale.z - 0.594f) < 0.01f)
                {
                    child.gameObject.SetActive(false);
                }
            }

            var courtGo = new GameObject("OfficeCourtyard");
            courtGo.transform.SetParent(transform, false);
            Courtyard = courtGo.AddComponent<OfficeCourtyard>();
            Courtyard.Setup(gameObject);

            var crewGo = new GameObject("OfficeCrew");
            crewGo.transform.SetParent(transform, false);
            Crew = crewGo.AddComponent<OfficeCrew>();
            Crew.Setup(gameObject);

            var studioGo = new GameObject("StudioScene");
            studioGo.transform.SetParent(transform, false);
            StudioSet = studioGo.AddComponent<StudioScene>();
            StudioSet.Setup(Sim, Courtyard, Crew);

            if (FounderMesh != null) FoundersCup = OfficeMug.AttachTo(FounderMesh);

            var fbGo = new GameObject("LiveOfficeFeedback");
            if (View != null)
            {
                fbGo.transform.SetParent(View, false);
                fbGo.transform.SetAsFirstSibling();
            }
            else
            {
                fbGo.transform.SetParent(transform, false);
            }
            LiveFeedbackRef = fbGo.AddComponent<LiveFeedback>();

            var audioGo = new GameObject("OfficeAudio");
            audioGo.transform.SetParent(transform, false);
            OfficeAudioRef = audioGo.AddComponent<OfficeAudio>();

            Refresh();
        }

        public override bool HostExampleAllowed(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.Contains("/atolyeoynanisornekprofili/")
                    || path.Contains("/inceleme/surum-080/")
                    || path.Contains("/inceleme/surum-0130/qa-"));
        }

        public override void NewShift()
        {
            ResetOffice();
            Nav("create");
        }

        public void BeginOffice(Dictionary<string, object> profile, string scenarioId = "garage", bool emptyLot = false)
        {
            FeedbackLoading = true;
            ResetOffice();
            InitializingProfile = true;
            base.NewShift();
            InitializingProfile = false;

            if (profile != null && profile.Count > 0)
            {
                BuildCategory = 0;
                Tool = "station";
                Station = new WorkstationMenu();
                var started = (emptyLot && scenarioId == "garage")
                    ? StartingScenarios.StartEmptyLot(Sim.State, profile)
                    : StartingScenarios.Start(Sim.State, profile, scenarioId);
                if (!started)
                {
                    Debug.LogError("Invalid scenario start " + scenarioId);
                    FeedbackLoading = false;
                    Nav("create");
                    return;
                }
                if (Person != null)
                {
                    if (emptyLot && scenarioId == "garage")
                    {
                        var r = StudioLayout.EMPTY_LOT_RECT;
                        var c = StudioLayout.Ground(new System.Numerics.Vector2(r.Position.X + r.Size.X * 0.5f, r.Position.Y + r.Size.Y * 0.5f));
                        Person.transform.position = new Vector3(c.X, 0f, c.Z);
                    }
                    else
                    {
                        Person.transform.position = new Vector3(0f, 0f, 1.95f);
                    }
                }
            }
            ClearDesign(true);
            Nav("play");
            FeedbackLoading = false;
            SyncLiveFeedback();
        }

        public override void TitlePage()
        {
            base.TitlePage();
            Btn("SaveSlots", Tx("Kayıtlar", "Saved games"), OpenSlots, 72, 533, 344, 46);
        }

        public override void PausePage()
        {
            base.PausePage();
            Btn("SaveSlots", Tx("Kaydet / Yükle", "Save / Load"), OpenSlots, 435, 367, 300, 46);
            if (DisplayPrefsGuideVisible && Sim.GuideMode == "hidden")
                Btn("GuideRestore", Tx("Şirket rehberini göster", "Show company guide"), () => OfficeHudRef.GuidePreference(this, "expanded"), 435, 308, 300, 46);
        }

        public override void SettingsPage()
        {
            SettingsPanel.Draw(this, () => Nav(StageBack), Refresh);
        }

        public void OpenSlots()
        {
            StageBack = Stage;
            SlotConfirmation = "";
            SlotNotice = "";
            SlotTarget = 0;
            Nav("slots");
        }

        public void SlotsPage()
        {
            var rows = new List<Dictionary<string, object>>();
            foreach (var id in new[] { 1, 2, 3, 0 })
                rows.Add(SaveSlots.Inspect(id));
            SaveSlotsPanel.Draw(this, rows, PlayingSession && StageBack == "pause", SlotAction, () => Nav(StageBack), SlotConfirmation, SlotTarget, SlotNotice);
        }

        public void SlotAction(string action, int id)
        {
            if (Stage != "slots" || id < 0 || id > 3) return;
            var canSave = PlayingSession && StageBack == "pause";
            var previous = SlotConfirmation;
            var previousSlot = SlotTarget;
            SlotConfirmation = "";
            SlotTarget = 0;
            SlotNotice = "";

            if ((action == "ask_save" || action == "ask_delete") && id > 0)
            {
                if (action == "ask_save" && !canSave) return;
                SlotConfirmation = action == "ask_save" ? "save" : "delete";
                SlotTarget = id;
            }
            else if ((action == "save" || action == "quick_save") && canSave)
            {
                var ok = false;
                if (id == 0 && action == "quick_save") ok = ChapterSave.SaveFrom(Sim.State);
                else if (id > 0 && action == "save")
                {
                    if (SaveSlots.Inspect(id).GetString("status", "empty") != "empty" && !(previous == "save" && previousSlot == id))
                    {
                        SlotAction("ask_save", id);
                        return;
                    }
                    ok = SaveSlots.SaveSlot(Sim.State, id);
                }
                SlotNotice = ok ? Tx("Kaydedildi.", "Saved.") : Tx("Kaydedilemedi. Önceki kayıt korundu.", "Save failed. Previous save preserved.");
            }
            else if (action == "delete" && id > 0 && previous == "delete" && previousSlot == id)
            {
                SlotNotice = SaveSlots.DeleteSlot(id) ? Tx("Kayıt silindi.", "Save deleted.") : Tx("Kayıt silinemedi.", "Could not delete save.");
            }
            else if (action == "load" || action == "recover" || action == "quick_load")
            {
                var incoming = new Shift();
                if (SaveSlots.LoadSlot(incoming.State, id))
                {
                    FeedbackLoading = true;
                    ResetOffice();
                    Generation += 1;
                    Sim = incoming;
                    PlayingSession = true;
                    TitlePose(false);
                    Evening = Sim.Phase == 7;
                    SyncGearScene();
                    SyncAnnex();
                    ClearDesign(true);
                    if (Sim.Founder.Count > 0 && Person != null) Person.transform.position = new Vector3(0f, 0f, 1.95f);
                    EventSeen = "";
                    EventHidden = false;
                    Nav("play");
                    FeedbackLoading = false;
                    SyncLiveFeedback();
                    return;
                }
                SlotNotice = Tx("Kayıt okunamadı. Mevcut oturum korundu.", "Could not read save. Current session preserved.");
            }
            Refresh();
        }

        public override void ResumeSlot()
        {
            FeedbackLoading = true;
            ResetOffice();
            base.ResumeSlot();
            if (PlayingSession)
            {
                ClearDesign(true);
                if (Sim.Founder.Count > 0 && Person != null) Person.transform.position = new Vector3(0f, 0f, 1.95f);
                Nav("play");
            }
            FeedbackLoading = false;
            SyncLiveFeedback();
        }

        public override void Nav(string s)
        {
            OfficeHudRef.NotificationsOpened = false;
            if (Stage == "play" && s != "play" && !Walk)
            {
                var snap = Orbit.SnapshotState();
                if (snap.Count > 0) _savedCam = snap;
            }
            if (s != "company")
            {
                ManagementMenu.LockedRoute = "";
                ManagementMenu.ResetInventory();
                ManagementMenu.LoansOpen = false;
                ManagementMenu.FairsOpen = false;
                ManagementMenu.TechOpen = false;
                ManagementMenu.ChartsOpen = false;
                ManagementMenu.AnnualReportsOpen = false;
            }
            if (s != "play") Quick.Clear();
            if (s == "title") ResetOffice();
            if (Stage == "play" && s != "play" && s != "pause" && s != "company")
            {
                ClearDesign(true);
                CancelWalk();
                if (!SceneWork && FounderAnimator != null) FounderAnimator.Play("Idle");
            }
            else if (Stage == "play" && s != "play" && Building)
            {
                ClearDesign(true);
            }
            base.Nav(s);
            if (s == "play" && !Walk)
            {
                if (_savedCam.Count > 0 && Orbit.RestoreState(IsoCamera, _savedCam))
                {
                    _savedCam.Clear();
                    SetActiveCamera(IsoCamera);
                    if (Courtyard != null && Courtyard.BackScreen != null)
                        Courtyard.SetView(false, IsoCamera.transform.position, Orbit.Center);
                }
                else
                {
                    FrameOffice();
                }
            }
        }

        public void FrameOffice()
        {
            var d = Data();
            if (Sim.Founder.Count == 0 && !Building && Sim.Phase <= 9 && d.GetInt("next", 1) == 1
                && d.GetList("room").Count == 0 && Person != null && Person.transform.position.z < 3.0f)
            {
                Orbit.ConfigureIso(IsoCamera, new Vector3(0f, 0.25f, 0.40f), 10.5f, 45f, 36f);
                SetActiveCamera(IsoCamera);
                if (Courtyard != null && Courtyard.BackScreen != null)
                    Courtyard.SetView(false, IsoCamera.transform.position, Orbit.Center);
                return;
            }
            if (d.GetBool("empty_lot", false))
            {
                var r = StudioLayout.EMPTY_LOT_RECT;
                var c = StudioLayout.Ground(new System.Numerics.Vector2(r.Position.X + r.Size.X * 0.5f, r.Position.Y + r.Size.Y * 0.5f));
                Orbit.ConfigureIso(IsoCamera, new Vector3(c.X, 0.0f, c.Z), Building ? 14.5f : 12.5f, 45f, 36f);
                SetActiveCamera(IsoCamera);
                if (Courtyard != null && Courtyard.BackScreen != null)
                    Courtyard.SetView(false, IsoCamera.transform.position, Orbit.Center);
                return;
            }
            var focus = new Vector3(0.45f, 0.20f, Building ? 3.15f : 2.75f);
            Orbit.ConfigureIso(IsoCamera, focus, Building ? 15.2f : 13.5f, 45f, 36f);
            SetActiveCamera(IsoCamera);
            if (Courtyard != null && Courtyard.BackScreen != null)
                Courtyard.SetView(false, IsoCamera.transform.position, Orbit.Center);
        }

        public void ClearDesign(bool full = false)
        {
            DragAnchor = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            MovingDrag = false;
            AreaDrag = false;
            AreaReport.Clear();
            FloorDrag = false;
            FloorStart = new Vector2Int(-1, -1);
            WallDrag = false;
            WallDragStartWorld = InfVec();
            WallDragStartEdge = "";
            WallEraseDrag = false;
            WallEraseStart = new Vector2Int(-1, -1);
            WallEraseStartEdge = "";
            BoxRoomDrag = false;
            BoxRoomStart = new Vector2Int(-1, -1);
            BoxRoomDims = Vector2Int.zero;
            BulldozeWalls.Clear();
            BulldozeFloors.Clear();
            BulldozeItems.Clear();
            BulldozeDrag = false;
            BulldozeDragStart = new Vector2Int(-1, -1);
            BulldozeDragMoved = false;
            LastHoverEdge = "";
            Candidate.Clear();
            Pinned = false;
            FirstCorner = new Vector2Int(-1, -1);
            RoomSecondCorner = false;
            if (full)
            {
                Building = false;
                StyleOpen = false;
                SelectedItem = "";
                SelectedRoom = "";
            }
            if (StudioSet != null) StudioSet.Preview(Data(), new Dictionary<string, object>(), false, Building);
        }

        public Dictionary<string, object> Data() => Sim.Studio.Count == 0 ? StudioLayout.Seed() : Sim.Studio;

        public bool ScenarioPending() => (Stage == "play" || Stage == "company") && StartingScenarios.Pending(Sim.State);

        public void ContinueScenario()
        {
            if (!StartingScenarios.Acknowledge(Sim.State)) return;
            Nav("play");
        }

        public bool LaunchPending() => (Stage == "play" || Stage == "company") && ProductPortfolio.Pending(Sim.State).Count > 0;

        public void ContinueLaunch()
        {
            ProductPortfolio.Acknowledge(Sim.State);
            Refresh();
        }

        public bool BankruptcyPending() => PlayingSession && InsolvencyTracker.IsBankrupt(Sim.State);

        private int BestValidSaveSlot()
        {
            var bestSlot = -1;
            var bestTime = DateTimeOffset.MinValue;
            foreach (var id in new[] { 0, 1, 2, 3 })
            {
                var info = SaveSlots.Inspect(id);
                var status = info.GetString("status", "empty");
                if (status != "healthy" && status != "recoverable") continue;
                var probe = new Shift();
                if (!SaveSlots.LoadSlot(probe.State, id) || InsolvencyTracker.IsBankrupt(probe.State)) continue;
                var basePath = SaveSlots.BaseFor(id);
                var mod = DateTimeOffset.MinValue;
                for (var g = 0; g < 2; g++)
                {
                    var f = $"{basePath}{g}.json";
                    if (File.Exists(f))
                    {
                        var wt = new DateTimeOffset(File.GetLastWriteTimeUtc(f));
                        if (wt > mod) mod = wt;
                    }
                }
                if (mod >= bestTime) { bestTime = mod; bestSlot = id; }
            }
            return bestSlot;
        }

        public bool HasValidSave() => BestValidSaveSlot() >= 0;

        public bool LoadLastValidSave()
        {
            var bestSlot = BestValidSaveSlot();
            if (bestSlot < 0) return false;
            var incoming = new Shift();
            if (!SaveSlots.LoadSlot(incoming.State, bestSlot)) return false;
            FeedbackLoading = true;
            ResetOffice();
            Generation += 1;
            Sim = incoming;
            PlayingSession = true;
            TitlePose(false);
            Evening = Sim.Phase == 7;
            SyncGearScene();
            SyncAnnex();
            ClearDesign(true);
            if (Sim.Founder.Count > 0 && Person != null) Person.transform.position = new Vector3(0f, 0f, 1.95f);
            EventSeen = "";
            EventHidden = false;
            Nav("play");
            FeedbackLoading = false;
            SyncLiveFeedback();
            return true;
        }

        public void ToggleCrisisDrawer() { CrisisDrawerOpen = !CrisisDrawerOpen; Refresh(); }
        public void OpenCrisisFromPanel() { Nav("play"); CrisisDrawerOpen = true; Refresh(); }

        public void ApplyCrisisMitigation(string optionId)
        {
            var res = CrisisDirector.ApplyMitigation(Sim.State, optionId);
            if (res.GetBool("ok", false)) NotifyOffice(Tx("Kriz önlemi uygulandı", "Crisis mitigation applied"));
            Refresh();
        }

        public void ToggleEvent() { EventHidden = !EventHidden; Refresh(); }

        public void ResolveEvent(string id)
        {
            if (CompanyEvents.Resolve(Sim.State, id))
            {
                EventHidden = false;
                EventSeen = "";
            }
            Refresh();
        }

        public bool EventPending() => Stage == "play" && Sim.CompanyEventsBook.GetDict("pending").Count > 0;

        public override void OnInput()
        {
            if (ScenarioPending())
            {
                if (Input.GetKeyDown(KeyCode.F5))
                {
                    var ok = ChapterSave.SaveFrom(Sim.State, ChapterSave.DefaultPath, false);
                    NotifyOffice(ok ? Tx("Kaydedildi", "Saved") : Tx("Kayıt başarısız", "Save failed"));
                }
                else if (Input.GetKeyDown(KeyCode.F9) && ValidSave()) ResumeSlot();
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                    ContinueScenario();
                return;
            }
            if (LaunchPending())
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                    ContinueLaunch();
                return;
            }
            if (EventPending() && Input.GetKeyDown(KeyCode.Escape))
            {
                if (EventHidden) Nav("pause");
                else ToggleEvent();
                return;
            }

            var backKey = Input.GetKeyDown(KeyCode.Escape);
            var backMouse = Input.GetMouseButtonDown(1);
            if ((backKey || backMouse) && Stage == "play" && OfficeHudRef.NotificationsOpened)
            {
                OfficeHudRef.ToggleNotifications(this);
                return;
            }
            if ((backKey || backMouse) && Stage == "slots")
            {
                if (SlotConfirmation != "") SlotAction("cancel", SlotTarget);
                else Nav(StageBack);
                return;
            }
            if ((backKey || backMouse) && ConfirmAction != "") { ConfirmAsk(""); return; }
            if ((backKey || backMouse) && Stage == "company")
            {
                if (!ManagementMenu.Back(this)) Nav("play");
                return;
            }
            if ((backKey || backMouse) && Stage == "play" && !Building && Quick.Active())
            {
                Quick.Close(this);
                return;
            }
            if ((backKey || (backMouse && Walk)) && Stage == "play" && Building)
            {
                if (StyleOpen) StyleOpen = false;
                else if (Candidate.Count == 0 && FirstCorner.x == -1 && !AreaDrag) ClearDesign(true);
                else ClearDesign();
                Refresh();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab) && (Stage == "play" || Stage == "company") && ConfirmAction == "")
            {
                if (Stage == "play") Section(Area);
                else ManagementMenu.CycleSection(this, (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ? -1 : 1);
                return;
            }

            if (Stage == "create")
            {
                if (backKey) Nav("title");
                return;
            }

            if (Stage == "play")
            {
                if (Input.GetKeyDown(KeyCode.F5))
                {
                    NotifyOffice(ChapterSave.SaveFrom(Sim.State) ? Tx("Kaydedildi", "Saved") : Tx("Kayıt başarısız", "Save failed"));
                    Refresh();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.F9))
                {
                    if (ValidSave()) ResumeSlot();
                    else { NotifyOffice(Tx("Kayıt bulunamadı", "No save found")); Refresh(); }
                    return;
                }
                if (!Building && Sim.Phase <= 8)
                {
                    if (Input.GetKeyDown(KeyCode.Space)) { SetSpeed(Sim.Office.GetInt("speed", 1) == 0 ? ResumeSpeed : 0); return; }
                    if (Input.GetKeyDown(KeyCode.Alpha1)) { SetSpeed(1); return; }
                    if (Input.GetKeyDown(KeyCode.Alpha2)) { SetSpeed(2); return; }
                    if (Input.GetKeyDown(KeyCode.Alpha3)) { SetSpeed(4); return; }
                    if (Input.GetKeyDown(KeyCode.Alpha4)) { SetSpeed(8); return; }
                }
                var orbitConsumed = !Walk && Orbit.Handle(IsoCamera, Data());
                if (Input.GetKeyDown(KeyCode.B)) { ToggleBuild(); return; }
                var ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                if (Input.GetKeyDown(KeyCode.Z) && ctrl && Building) { UndoBuild(); return; }
                if (Input.GetKeyDown(KeyCode.R) && Building) { RotatePlacement(); return; }
                if (Input.GetKeyDown(KeyCode.Delete) && Building && Tool == "bulldoze" && Candidate.Count > 0) { ConfirmLayout(); return; }
                if (backKey && Building && Tool == "bulldoze" && Candidate.Count > 0) { ClearBulldozeSelection(); return; }
                if (Input.GetKeyDown(KeyCode.V)) { ToggleStudioCam(); return; }
                if (Input.GetKeyDown(KeyCode.H)) { ToggleHeatmap(); return; }
                if (Input.GetKeyDown(KeyCode.Return) && Building && Candidate.Count > 0) { ConfirmLayout(); return; }

                var overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!Building && !Walk && !overUi)
                {
                    if (!orbitConsumed && Input.GetMouseButtonUp(1))
                    {
                        var hit = PlaneHit(Input.mousePosition);
                        if (IsFinite(hit)) WalkToPoint(hit, true);
                    }
                    else if (Input.GetMouseButtonDown(0))
                    {
                        var hit = PlaneHit(Input.mousePosition);
                        if (IsFinite(hit))
                        {
                            var picked = PickItemAt(hit);
                            if (!string.IsNullOrEmpty(picked))
                            {
                                SelectedItem = picked;
                                Refresh();
                            }
                            else
                            {
                                WalkToPoint(hit, true);
                            }
                        }
                    }
                }
                else if (Building && !Walk && !orbitConsumed)
                {
                    HandleBuildPointer(overUi);
                }
            }
            base.OnInput();
        }

        private string PickItemAt(Vector3 worldHit)
        {
            var cell = StudioLayout.Cell(ToSys(worldHit));
            var items = Data().GetDict("items");
            foreach (var kv in items)
            {
                if (kv.Value is not Dictionary<string, object> item) continue;
                var fp = StudioLayout.Footprint(item);
                if (fp.Contains(cell)) return kv.Key;
            }
            return "";
        }

        private bool _floorDragActive;
        private bool _boxRoomDragActive;

        private void HandleBuildPointer(bool overUi)
        {
            if (overUi) return;
            var hit = PlaneHit(Input.mousePosition);
            if (!IsFinite(hit)) return;
            var d = Data();
            var cell = StudioLayout.Cell(ToSys(hit));
            var oList = StudioLayout.C.GetList("origin");
            var origin = new System.Numerics.Vector2((float)Convert.ToDouble(oList[0]), (float)Convert.ToDouble(oList[1]));
            var cs = (float)StudioLayout.C.GetDouble("cell", 0.6);

            if (Tool == "select")
            {
                if (Input.GetMouseButtonDown(0))
                {
                    SelectedItem = PickItemAt(hit);
                    Refresh();
                }
                return;
            }

            if (Tool == "bulldoze")
            {
                if (Input.GetMouseButtonDown(0))
                {
                    var picked = PickItemAt(hit);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        Candidate = new Dictionary<string, object> { ["op"] = "remove", ["id"] = picked };
                        Pinned = true;
                        ConfirmLayout();
                        return;
                    }
                    var edge = FreeformWalls.NearestEdge(ToSys(hit), origin, cs);
                    if (!string.IsNullOrEmpty(edge) && d.GetDict("walls").ContainsKey(edge))
                    {
                        Candidate = new Dictionary<string, object> { ["op"] = "remove_wall", ["edge"] = edge };
                        Pinned = true;
                        ConfirmLayout();
                        return;
                    }
                    if (!string.IsNullOrEmpty(FloorTiles.FloorAt(d, cell)))
                    {
                        Candidate = new Dictionary<string, object>
                        {
                            ["op"] = "remove_floors",
                            ["cells"] = new List<object> { new List<object> { cell.X, cell.Y } },
                        };
                        Pinned = true;
                        ConfirmLayout();
                    }
                }
                return;
            }

            if (Tool == "floor_paint")
            {
                if (Input.GetMouseButtonDown(0))
                {
                    FloorStart = new Vector2Int(cell.X, cell.Y);
                    _floorDragActive = true;
                }
                if (_floorDragActive && (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0)))
                {
                    var cells = FloorTiles.RectCells(new CoreV2Int(FloorStart.x, FloorStart.y), cell);
                    var rawCells = new List<object>(cells.Count);
                    foreach (var c in cells) rawCells.Add(new List<object> { c.X, c.Y });
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "set_floors",
                        ["floor"] = FloorType,
                        ["cells"] = rawCells,
                    };
                    StudioSet?.Preview(d, Candidate, PlacementReason() == "", true);
                    if (Input.GetMouseButtonUp(0))
                    {
                        _floorDragActive = false;
                        FloorStart = new Vector2Int(-1, -1);
                        Pinned = true;
                        ConfirmLayout();
                    }
                }
                return;
            }

            if (Tool == "box_room")
            {
                if (Input.GetMouseButtonDown(0))
                {
                    FirstCorner = new Vector2Int(cell.X, cell.Y);
                    _boxRoomDragActive = true;
                }
                if (_boxRoomDragActive && (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0)))
                {
                    var x0 = Math.Min(FirstCorner.x, cell.X);
                    var y0 = Math.Min(FirstCorner.y, cell.Y);
                    var x1 = Math.Max(FirstCorner.x, cell.X);
                    var y1 = Math.Max(FirstCorner.y, cell.Y);
                    var edges = new List<object>();
                    for (int x = x0; x <= x1; x++)
                    {
                        edges.Add(FreeformWalls.EdgeKey("h", x, y0));
                        edges.Add(FreeformWalls.EdgeKey("h", x, y1 + 1));
                    }
                    for (int y = y0; y <= y1; y++)
                    {
                        edges.Add(FreeformWalls.EdgeKey("v", x0, y));
                        edges.Add(FreeformWalls.EdgeKey("v", x1 + 1, y));
                    }
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "add_walls",
                        ["type"] = FreeWallType,
                        ["kind"] = FreeWallKind,
                        ["edges"] = edges,
                    };
                    StudioSet?.Preview(d, Candidate, PlacementReason() == "", true);
                    if (Input.GetMouseButtonUp(0))
                    {
                        _boxRoomDragActive = false;
                        FirstCorner = new Vector2Int(-1, -1);
                        Pinned = true;
                        ConfirmLayout();
                    }
                }
                return;
            }

            if (Tool == "free_wall" || Tool == "free_door" || Tool == "free_window")
            {
                var edge = FreeformWalls.NearestEdge(ToSys(hit), origin, cs);
                if (string.IsNullOrEmpty(edge)) return;
                if (Tool == "free_wall")
                {
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "add_wall",
                        ["edge"] = edge,
                        ["type"] = FreeWallType,
                        ["kind"] = FreeWallKind,
                    };
                }
                else if (Tool == "free_door")
                {
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "set_wall_door",
                        ["edge"] = edge,
                        ["door"] = true,
                        ["door_type"] = FreeDoorType,
                    };
                }
                else
                {
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "set_wall_window",
                        ["edge"] = edge,
                        ["window"] = true,
                    };
                }
                StudioSet?.Preview(d, Candidate, PlacementReason() == "", true);
                if (Input.GetMouseButtonDown(0))
                {
                    Pinned = true;
                    ConfirmLayout();
                }
                return;
            }

            // Single-item / station placement
            if (Tool == "station" || Tool == "desk" || Tool == "pc" || Tool == "lamp"
                || Tool == "rack" || Tool == "ac" || Tool == "coffee" || Tool == "plant"
                || Tool == "sofa" || Tool == "meeting")
            {
                var putCand = new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["kind"] = Tool == "station" ? "desk" : Tool,
                    ["pos"] = new List<object> { cell.X, cell.Y },
                    ["rot"] = RotationSlot,
                };
                if (Tool == "station") putCand["pc_tier"] = 0;
                if (Tier > 0) putCand["tier"] = Tier;
                Candidate = putCand;
                StudioSet?.Preview(d, Candidate, PlacementReason() == "", true);
                if (Input.GetMouseButtonDown(0))
                {
                    Pinned = true;
                    ConfirmLayout();
                }
            }
        }

        public void ToggleStudioCam()
        {
            OfficeHudRef.NotificationsOpened = false;
            Quick.Clear();
            StopDesk();
            ClearDesign(true);
            Walk = !Walk;
            if (Person != null) Person.SetActive(!Walk);
            if (Walk && PovCamera != null && Person != null)
            {
                PovCamera.transform.position = Person.transform.position + new Vector3(0f, 1.49f, 0f);
                CursorYaw = 0f;
                ViewPitch = -0.11f;
                PovCamera.transform.localEulerAngles = new Vector3(ViewPitch * Mathf.Rad2Deg, CursorYaw * Mathf.Rad2Deg, 0f);
                SetActiveCamera(PovCamera);
            }
            else if (Person != null && PovCamera != null)
            {
                Person.transform.position = new Vector3(PovCamera.transform.position.x, 0f, PovCamera.transform.position.z);
                FrameOffice();
            }
            Refresh();
        }

        public void ToggleHeatmap()
        {
            HeatmapEnabled = !HeatmapEnabled;
            if (StudioSet != null) StudioSet.SetHeatmapEnabled(HeatmapEnabled, Data());
            Refresh();
        }

        public void OpenStyle()
        {
            if (!Building) ToggleBuild();
            ToggleStylePanel(true);
        }

        public void ToggleBuild()
        {
            OfficeHudRef.NotificationsOpened = false;
            Quick.Clear();
            StopDesk();
            if (Walk) ToggleStudioCam();
            Building = !Building;
            if (!Building) StyleOpen = false;
            ClearDesign(!Building);
            StudioNote = "";
            Refresh();
        }

        public void ToggleStylePanel(bool? forceState = null)
        {
            StyleOpen = forceState ?? !StyleOpen;
            Refresh();
        }

        public void ApplyOfficeStyle()
        {
            _lastStyleKey = string.Join("|", Sim.OfficeStyle.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}"));
            OfficeStyle.Apply(gameObject, Sim.OfficeStyle, StudioSet, Courtyard, SunLight, DeskAccent, RackAccent);
        }

        public void SelectBuildGroup(int i)
        {
            if (i >= 0 && i < BuildGroups.Length)
            {
                BuildCategory = i;
                ChooseTool(BuildGroups[i][0]);
            }
        }

        public void ChooseTool(string k)
        {
            if (k == "chair") return;
            if (k == "style") { ToggleStylePanel(); return; }
            if (k == "bulldoze") BuildCategory = -1;
            else
            {
                var inParts = BuildCategory == 1 && (k == "desk" || k == "pc" || k == "monitor" || k == "headset");
                for (var i = 0; i < BuildGroups.Length; i++)
                {
                    if (!inParts && Array.IndexOf(BuildGroups[i], k) >= 0) { BuildCategory = i; break; }
                }
                if (k == "area" || k == "desk" || k == "pc" || k == "monitor" || k == "headset") BuildCategory = 1;
                if (k == "depot" || k == "move") BuildCategory = 3;
            }
            Tier = 0;
            StudioNote = "";
            Tool = k;
            if (k == "ac") RotationSlot = 0;
            ClearDesign();
            Refresh();
        }

        public Vector3 PlaneHit(Vector2 screen)
        {
            var cam = Camera.main ?? IsoCamera;
            if (cam == null) return InfVec();
            var ray = cam.ScreenPointToRay(screen);
            if (Mathf.Abs(ray.direction.y) < 0.0001f) return InfVec();
            var t = -ray.origin.y / ray.direction.y;
            return t >= 0f ? ray.origin + ray.direction * t : InfVec();
        }

        public bool IsRoomTool(string t = "")
        {
            var cur = string.IsNullOrEmpty(t) ? Tool : t;
            return cur == "room" || cur == "office_room" || cur == "resize_room";
        }

        public bool IsFreeWallTool(string t = "")
        {
            var cur = string.IsNullOrEmpty(t) ? Tool : t;
            return cur == "box_room" || cur == "free_wall" || cur == "free_door" || cur == "free_window" || cur == "free_erase";
        }

        public bool IsFloorTool(string t = "")
        {
            var cur = string.IsNullOrEmpty(t) ? Tool : t;
            return cur == "floor_paint" || cur == "floor_erase";
        }

        public void RotatePlacement()
        {
            if (Tool == "floor_paint")
            {
                var ftypes = FloorTiles.Ids();
                if (ftypes.Count > 0) FloorType = ftypes[(ftypes.IndexOf(FloorType) + 1) % ftypes.Count];
                OfficeAudioRef?.Cue("rotate");
                UpdateStudioContext();
                return;
            }
            if (Tool == "free_door")
            {
                var dtypes = FreeformWalls.DoorTypes;
                FreeDoorType = dtypes[(dtypes.IndexOf(FreeDoorType) + 1) % dtypes.Count];
                OfficeAudioRef?.Cue("rotate");
                UpdateStudioContext();
                return;
            }
            if (Tool == "free_wall" || Tool == "box_room")
            {
                var wtypes = FreeformWalls.WallTypes;
                FreeWallType = wtypes[(wtypes.IndexOf(FreeWallType) + 1) % wtypes.Count];
                FreeWallKind = FreeformWalls.WallSpec(FreeWallType).GetString("kind", "office");
                OfficeAudioRef?.Cue("rotate");
                UpdateStudioContext();
                return;
            }
            if (IsRoomTool())
            {
                var sides = new[] { "S", "N", "E", "W" };
                var idx = Array.IndexOf(sides, RoomDoorSide);
                RoomDoorSide = sides[(idx + 1) % sides.Length];
                OfficeAudioRef?.Cue("rotate");
                UpdateStudioContext();
                return;
            }
            RotationSlot = (RotationSlot + 1) % 4;
            OfficeAudioRef?.Cue("rotate");
            if (Candidate.ContainsKey("rot"))
            {
                Candidate["rot"] = RotationSlot;
                if (Candidate.GetString("op", "") == "template_batch" || Candidate.GetString("op", "") == "place_blueprint")
                    RefreshArea();
                else
                {
                    var why = PlacementReason();
                    StudioSet?.Preview(Data(), Candidate, why == "", true);
                    UpdateStudioContext(why);
                }
            }
        }

        public string PlacementReason()
        {
            if (Candidate.Count == 0) return "";
            var op = Candidate.GetString("op", "");
            if (op == "template_batch" || op == "place_blueprint") return AreaReport.GetString("reason", "unknown");
            var why = Sim.StudioReason(Candidate);
            if (why != "") return why;
            if (op == "set_floors" || op == "remove_floors" || op == "remove_wall" || op == "remove_walls"
                || op == "set_wall_door" || op == "set_wall_window") return "";
            if (op == "room" || op == "add_room" || op == "resize_room" || op == "remove_room"
                || op == "put" || op == "move" || op == "install")
            {
                var proposed = StudioLayout.Draft(Data());
                if (!StudioLayout.Apply(proposed, Candidate, Sim.Cash)) return "occupied";
                var actor = Walk && PovCamera != null ? PovCamera.transform.position : (Person != null ? Person.transform.position : Vector3.zero);
                actor.y = 0f;
                if (StudioLayout.Obstructed(proposed, ToSys(actor), ToSys(actor))) return "founder_here";
                if (Sim.Phase <= 8 && Crew != null)
                {
                    foreach (var w in Crew.Records)
                    {
                        var pos = new SysVector3((float)w.GetDouble("x", 0), 0f, (float)w.GetDouble("z", 0));
                        if (w.GetString("mode", "away") != "away" && StudioLayout.Obstructed(proposed, pos, pos))
                            return "worker_here";
                    }
                }
            }
            return "";
        }

        public void ConfirmLayout()
        {
            var why = PlacementReason();
            if (Candidate.Count == 0 || !Pinned) return;
            var op = Candidate.GetString("op", "");
            var trackUndo = Array.IndexOf(UndoBuildOps, op) >= 0;
            Dictionary<string, object> undoSnap = null;
            if (trackUndo)
            {
                undoSnap = new Dictionary<string, object>
                {
                    ["studio"] = JsonHelper.ParseDict(JsonHelper.Stringify(Data())),
                    ["cash"] = Sim.Cash,
                };
            }
            if (why != "" || !Sim.StudioAction(Candidate))
            {
                StudioNote = TextReason(why);
                Refresh();
                return;
            }
            if (trackUndo && undoSnap != null)
            {
                _buildUndoStack.Add(undoSnap);
                if (_buildUndoStack.Count > MaxBuildUndo) _buildUndoStack.RemoveAt(0);
            }
            OfficeAudioRef?.Cue("place");
            if (op == "store" || op == "remove" || op == "room" || op == "add_room" || op == "resize_room" || op == "remove_room" || op == "bulldoze")
            {
                SelectedItem = "";
                SelectedRoom = "";
            }
            if (op == "install" || op == "upgrade" || op == "store") { Tool = "select"; DepotId = ""; }
            if (op == "move" || op == "resize_room" || op == "remove_room") Tool = "select";
            ClearDesign();
            StudioNote = Tx("Uygulandı", "Applied");
            Refresh();
        }

        public bool UndoBuild()
        {
            if (_buildUndoStack.Count == 0) return false;
            var snap = _buildUndoStack[_buildUndoStack.Count - 1];
            _buildUndoStack.RemoveAt(_buildUndoStack.Count - 1);
            Sim.Studio = snap.GetDict("studio");
            Sim.Cash = snap.GetInt("cash", Sim.Cash);
            ClearDesign();
            StudioNote = Tx("Geri alındı", "Undone");
            NotifyOffice(StudioNote);
            OfficeAudioRef?.Cue("rotate");
            Refresh();
            return true;
        }

        public void ClearBulldozeSelection()
        {
            BulldozeWalls.Clear();
            BulldozeFloors.Clear();
            BulldozeItems.Clear();
            BulldozeDrag = false;
            BulldozeDragStart = new Vector2Int(-1, -1);
            BulldozeDragMoved = false;
            Candidate.Clear();
            Pinned = false;
            StudioSet?.Preview(Data(), new Dictionary<string, object>(), true, true);
            Refresh();
        }

        public void MoveItem()
        {
            BuildCategory = 3;
            var items = Data().GetDict("items");
            if (!items.ContainsKey(SelectedItem)) return;
            if (Walk) ToggleStudioCam();
            Building = true;
            Tool = "move";
            RotationSlot = items.GetDict(SelectedItem).GetInt("rot", 0);
            ClearDesign();
            Refresh();
        }

        public void RemoveItem()
        {
            if (!Data().GetDict("items").ContainsKey(SelectedItem)) return;
            Candidate = new Dictionary<string, object> { ["op"] = "remove", ["id"] = SelectedItem };
            Pinned = true;
            Refresh();
        }

        public void QueueStore()
        {
            Candidate = new Dictionary<string, object> { ["op"] = "store", ["id"] = SelectedItem };
            Pinned = true;
            Refresh();
        }

        public void PowerItem()
        {
            if (!Data().GetDict("items").ContainsKey(SelectedItem)) return;
            StudioNote = Sim.StudioAction(new Dictionary<string, object> { ["op"] = "power", ["id"] = SelectedItem })
                ? Tx("Cihazın güç durumu güncellendi", "Device power state updated")
                : TextReason("plant_busy");
            Refresh();
        }

        public void FanDrill()
        {
            if (Data().GetDict("items").ContainsKey(SelectedItem)
                && !Sim.StudioAction(new Dictionary<string, object> { ["op"] = "fault", ["id"] = SelectedItem }))
                StudioNote = TextReason("plant_busy");
            Refresh();
        }

        public bool Unified() => PlayingSession && Stage != "title" && Stage != "create" && Data().GetInt("scope", 0) == 1;

        public override void PositionOps()
        {
            base.PositionOps();
            var id = InspectedFixture;
            var items = Data().GetDict("items");
            if (!items.ContainsKey(id)) id = "annex_cooler";
            if (Unified() && items.ContainsKey(id) && StudioSet != null && OpsCam != null)
            {
                var target = StudioSet.Center(items.GetDict(id)) + Vector3.up * 0.65f;
                var offset = CloseView ? new Vector3(-1.23f, 0.76f, 2.05f) : new Vector3(4.4f, 5.68f, 8.35f);
                OpsCam.transform.position = target + offset;
                OpsCam.transform.LookAt(target);
            }
        }

        public void CancelWalk()
        {
            ApproachingDesk = "";
            ReleaseCoffee();
            MotionTicket += 1;
            Route.Clear();
            RouteRerouted = false;
            Arrival = null;
            SceneWalk = false;
            WalkSpeed = 0f;
        }

        public bool WalkToPoint(Vector3 target, bool snap = true)
        {
            if (Walk || Building || SceneWork || Working || Stage != "play" || ConfirmAction != "" || Person == null) return false;
            if (!IsFinite(target)) { NotifyOffice(Tx("Bu noktaya yürünemiyor", "Cannot walk to this spot")); return false; }
            var flat = new Vector3(target.x, 0f, target.z);
            var d = Data();
            if (d.GetBool("empty_lot", false))
            {
                var r = StudioLayout.EMPTY_LOT_RECT;
                var lo = StudioLayout.Ground(new System.Numerics.Vector2(r.Position.X, r.Position.Y));
                var hi = StudioLayout.Ground(new System.Numerics.Vector2(r.End.X, r.End.Y));
                flat.x = Mathf.Clamp(flat.x, lo.X + 0.35f, hi.X - 0.35f);
                flat.z = Mathf.Clamp(flat.z, lo.Z + 0.35f, hi.Z - 0.35f);
            }
            var extra = Annex != null && Annex.activeSelf;
            var pathSys = snap
                ? StudioNavigation.ClickWalkPath(d, ToSys(Person.transform.position), ToSys(flat), extra, 1.25f)
                : StudioNavigation.InteractionPath(d, ToSys(Person.transform.position), ToSys(flat), extra);
            if (pathSys.Count == 0)
            {
                CancelWalk();
                if (FounderAnimator != null) { FounderAnimator.speed = 1f; FounderAnimator.Play("Idle"); }
                StudioNote = Tx("Bu noktaya yürünemiyor", "Cannot walk to this spot");
                NotifyOffice(StudioNote);
                Debug.Log($"[SaaSGame] WalkToPoint target={flat} route=0");
                return false;
            }
            var unityPath = pathSys.Select(ToUnity).ToList();
            Go(unityPath[unityPath.Count - 1], null, "", false, unityPath);
            Debug.Log($"[SaaSGame] WalkToPoint target={flat} route={Route.Count}");
            return Route.Count > 0;
        }

        public void Go(Vector3 target, Action done = null, string blocked = "", bool coffeeRoute = false, List<Vector3> precomputedRoute = null)
        {
            if (Walk || Building || SceneWork || Working || Person == null) return;
            target.y = 0f;
            var wasWalking = SceneWalk && WalkSpeed > 0.01f;
            var prevSpeed = WalkSpeed;
            CancelWalk();
            Route = precomputedRoute != null
                ? new List<Vector3>(precomputedRoute)
                : StudioNavigation.InteractionPath(Data(), ToSys(Person.transform.position), ToSys(target), Annex != null && Annex.activeSelf).Select(ToUnity).ToList();
            if (Route.Count > 0)
            {
                if (coffeeRoute && Crew != null && !Crew.ReserveFounderCoffee())
                {
                    CancelWalk();
                    CoffeeBusy();
                    return;
                }
                var ticket = MotionTicket;
                if (done != null)
                {
                    Arrival = () =>
                    {
                        if (ticket != MotionTicket || Route.Count > 0 || Stage != "play" || Building || Walk) return;
                        MotionTicket += 1;
                        done();
                    };
                }
                SceneWalk = true;
                WalkSpeed = wasWalking ? prevSpeed : FounderWalkSpeed * 0.78f;
                FounderAnimator?.Play("Walk");
            }
            else
            {
                CancelWalk();
                FounderAnimator?.Play("Idle");
                StudioNote = !string.IsNullOrEmpty(blocked) ? blocked : Tx("Yol kapalı", "Path blocked");
                NotifyOffice(StudioNote);
                Refresh();
            }
        }

        public override void MoveView(Vector3 proposed)
        {
            if (Stage != "play" || PovCamera == null) { base.MoveView(proposed); return; }
            var before = PovCamera.transform.position;
            proposed.y = before.y;
            var extra = Annex != null && Annex.activeSelf;
            if (StudioNavigation.Open(Data(), ToSys(before), ToSys(proposed), extra))
                PovCamera.transform.position = proposed;
            else
            {
                var x = new Vector3(proposed.x, before.y, before.z);
                var z = new Vector3(before.x, before.y, proposed.z);
                if (StudioNavigation.Open(Data(), ToSys(before), ToSys(x), extra)) PovCamera.transform.position = x;
                else if (StudioNavigation.Open(Data(), ToSys(before), ToSys(z), extra)) PovCamera.transform.position = z;
            }
        }

        public Light SunLight => NightLight;

        public void OfficeAction(string id)
        {
            switch (id)
            {
                case "activate": Sim.Activate(); break;
                case "wait": Sim.RunHosting(false); break;
                case "rent": Sim.RunHosting(true); break;
                case "evening": Evening = !Evening; break;
                case "overtime": Sim.ManagementAction("overtime"); break;
                default:
                    if (!Sim.ManagementAction(id))
                        Sim.CompanyAction(id);
                    break;
            }
            Refresh();
        }

        public void PauseOrder()
        {
            CancelWalk();
            SceneWork = false;
            Refresh();
        }

        public void RequestCancel()
        {
            Sim.CompanyAction("cancel");
            Refresh();
        }

        public void AcceptBoardJob(string id)
        {
            Sim.StudioAction(new Dictionary<string, object> { ["op"] = "accept_board", ["id"] = id });
            Refresh();
        }

        public void BeginArea(string name)
        {
            AreaName = name;
            ChooseTool("area");
        }

        public bool FounderUsingDesk(string deskId)
            => !string.IsNullOrEmpty(deskId) && WorkingDesk == deskId && SceneWork;

        public void FreezeFounderStride()
        {
            if (Route.Count > 0 && FounderAnimator != null) FounderAnimator.speed = 0f;
        }

        public override void OnTick(float delta)
        {
            if (BankruptcyPending())
            {
                FreezeFounderStride();
                if (Sim.Office.GetInt("speed", 0) != 0) Sim.Office["speed"] = 0;
                return;
            }
            if (ScenarioPending() || LaunchPending()) { FreezeFounderStride(); return; }
            if (EventPending())
            {
                FreezeFounderStride();
                var p = Sim.CompanyEventsBook.GetDict("pending");
                var current = $"{p.GetInt("day", 0)}:{p.GetString("kind", "")}";
                if (EventSeen != current) { EventSeen = current; EventHidden = false; Refresh(); }
                return;
            }
            EventSeen = "";
            EventHidden = false;

            SyncLiveFeedback(delta);
            if (StudioSet != null && Courtyard != null && Courtyard.BackScreen != null && IsoCamera != null)
            {
                Courtyard.SetView(Walk && Stage == "play", IsoCamera.transform.position, Orbit.Center);
                if (FoundersCup != null) FoundersCup.SetActive(CoffeeTime > 0f && !Walk && (Stage == "play" || Stage == "pause"));
            }
            if (Crew != null)
                Crew.SetFounderVisualPos(Walk && PovCamera != null ? PovCamera.transform.position : (Person != null ? Person.transform.position : Vector3.zero),
                    PlayingSession && (Stage == "play" || Stage == "pause") && Sim.Phase <= 8);

            if (Stage != "play" || StudioSet == null || ConfirmAction != "") { FreezeFounderStride(); return; }
            if (!Walk && IsoCamera != null) Orbit.Tick(IsoCamera, delta, Data());
            Quick.Tick(this, delta);
            if (ToastTime > 0f)
            {
                ToastTime -= delta;
                if (ToastTime <= 0f) { Toast = ""; Refresh(); }
            }
            if (Sim.Phase <= 8 && (Building || Sim.Office.GetInt("speed", 1) == 0)) { FreezeFounderStride(); return; }

            base.OnTick(delta);
            TickOffice(delta);
            if (Walk && PovCamera != null)
            {
                var look = (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
                ViewPitch = Mathf.Clamp(ViewPitch + delta * look, -0.85f, 0.55f);
                var e = PovCamera.transform.localEulerAngles;
                e.x = ViewPitch * Mathf.Rad2Deg;
                PovCamera.transform.localEulerAngles = e;
            }
            StudioSet.Signals(Data(), Walk && PovCamera != null ? PovCamera.transform.position : (Person != null ? Person.transform.position : Vector3.zero), false);
            AdvanceFounderRoute(delta);
        }

        private void AdvanceFounderRoute(float delta)
        {
            if (Route.Count == 0 || Walk || Person == null) return;
            var gameSpd = Sim.Phase <= 8 ? Mathf.Clamp(Sim.Office.GetInt("speed", 1), 0, 8) : 1;
            if (gameSpd == 0 || Building || Stage != "play" || ConfirmAction != "" || LaunchPending() || EventPending() || BankruptcyPending() || ScenarioPending())
            {
                FreezeFounderStride();
                return;
            }
            var extra = Annex != null && Annex.activeSelf;
            var layout = Data();
            var remTime = Mathf.Max(0f, delta) * gameSpd;
            while (Route.Count > 0 && remTime > 0.000001f)
            {
                var dt = Mathf.Min(remTime, 1f / 120f);
                remTime -= dt;
                var wp = Route[0];
                var dist = Vector3.Distance(Person.transform.position, wp);
                var desired = FounderWalkSpeed * (dist < 0.65f ? Mathf.Clamp(dist / 0.65f, 0.28f, 1f) : 1f);
                WalkSpeed = Mathf.MoveTowards(WalkSpeed, desired, dt * FounderWalkAccel);
                var step = Mathf.Min(WalkSpeed * dt, FounderNavStep);
                var next = Vector3.MoveTowards(Person.transform.position, wp, step);
                if (!StudioNavigation.Open(layout, ToSys(Person.transform.position), ToSys(next), extra))
                {
                    CancelWalk();
                    if (FounderAnimator != null) { FounderAnimator.speed = 1f; FounderAnimator.Play("Idle"); }
                    NotifyOffice(Tx("Yol kapalı", "Path blocked"));
                    Refresh();
                    return;
                }
                next.y = 0f;
                var dir = next - Person.transform.position;
                if (dir.sqrMagnitude > 0.000004f)
                    Person.transform.localRotation = Quaternion.Slerp(Person.transform.localRotation, Quaternion.LookRotation(dir.normalized), 1f - Mathf.Exp(-dt * FounderTurnRate));
                Person.transform.position = next;
                FounderStepPhase += Vector3.Distance(next, wp) < 0.001f ? dist * 1.8f : step * 1.8f;
                if (Vector3.Distance(Person.transform.position, wp) <= 0.005f) Route.RemoveAt(0);
            }
            if (FounderAnimator != null)
                FounderAnimator.speed = Mathf.Clamp(WalkSpeed / FounderWalkSpeed * 1.8f * Mathf.Pow(gameSpd, 1f / 3f), 0.7f, 3.6f);
            if (Route.Count == 0)
            {
                SceneWalk = false;
                if (FounderAnimator != null) { FounderAnimator.speed = 1f; FounderAnimator.Play("Idle"); }
                var done = Arrival;
                Arrival = null;
                done?.Invoke();
            }
        }

        public void ReleaseCoffee()
        {
            Crew?.ReleaseFounderCoffee();
            if (FoundersCup != null) FoundersCup.SetActive(false);
            CoffeeTime = 0f;
        }

        public void StopDesk()
        {
            CancelWalk();
            SceneWork = false;
            Working = false;
            GettingUp = false;
            PoseTime = 0f;
            if (FounderAnimator != null) { FounderAnimator.speed = 1f; FounderAnimator.Play("Idle"); }
            if (OfficeChair != null) { var p = OfficeChair.transform.localPosition; p.z = 0.47f; OfficeChair.transform.localPosition = p; }
            if (StudioSet != null && StudioSet.Chair != null) StudioSet.Chair.SetActive(false);
        }

        public bool SyncLiveFeedback(float delta = 0f)
        {
            if (FeedbackLoading || LiveFeedbackRef == null || OfficeAudioRef == null || StudioSet == null) return false;
            var modalOpen = ConfirmAction != "" || ScenarioPending() || LaunchPending() || (EventPending() && !EventHidden);
            var cues = LiveFeedbackRef.Tick(Sim, delta, PlayingSession, Stage, modalOpen, Walk, Building, Crew, Camera.main ?? IsoCamera, Locale == "tr");
            var active = PlayingSession && Stage == "play" && !Building && ConfirmAction == "" && (Sim.Phase > 8 || Sim.Office.GetInt("speed", 0) > 0);
            var typing = active ? StudioSet.LiveDisplays.Count : 0;
            var coffee = active && CoffeeTime > 0f;
            var camDist = Walk ? 1.8f : Orbit.CurrentSize;
            var floorId = OfficeStyle.Current(Sim.OfficeStyle).GetString("floor", "wood");
            OfficeAudioRef.UpdateScene(delta, active, typing, coffee, -1f, false, null, floorId,
                new Dictionary<string, object> { ["cam_dist"] = camDist });
            if (active && FounderStepPhase >= 1f)
            {
                FounderStepPhase %= 1f;
                OfficeAudioRef.RegisterStep(SceneWalk && Route.Count > 0 ? Mathf.Clamp(WalkSpeed / 1.25f, 0.85f, 1.35f) : 1f, floorId);
            }
            var paid = false;
            var alarm = false;
            foreach (var c in cues)
            {
                var k = c.GetString("kind", "");
                if (k == "delivery" || (k == "receipt" && c.GetInt("amount", 0) > 0)) paid = true;
                if (k == "fault") alarm = true;
            }
            if (paid) OfficeAudioRef.Cue("payment");
            if (alarm) OfficeAudioRef.Cue("fault");
            return paid;
        }

        public void ResetOffice()
        {
            _savedCam.Clear();
            _buildUndoStack.Clear();
            LiveFeedbackRef?.ResetSession();
            OfficeAudioRef?.ResetScene();
            Quick.Clear();
            BuildCategory = 2;
            Tool = "room";
            ManagementMenu.ResetInventory();
            ManagementMenu.Category = 0;
            ManagementMenu.Message = "";
            Area = 0;
            StopDesk();
            Walk = false;
            WorkingDesk = "";
            StudioNote = "";
            SiteKey = "";
            InspectedFixture = "";
            ResumeSpeed = 1;
            FounderStepPhase = 0f;
            Toast = "";
            ToastTime = 0f;
            _insolvencyRecoveredSeen = 0;
            _insolvencyResignedSeen = 0;
            Crew?.ResetCrew();
            _lastStyleKey = "__init__";
        }

        public void NotifyOffice(string message) { Toast = message; ToastTime = 4f; }

        public void SetSpeed(int speed)
        {
            if (BankruptcyPending() || ScenarioPending() || LaunchPending() || EventPending()) return;
            if (!OfficeClock.Speeds.Contains(speed) || Building || (Sim.Office.ContainsKey("night") && OfficeClock.NightInfo(Sim.State).GetBool("waiting", false)))
                return;
            if (Sim.Office.GetInt("speed", 1) > 0) ResumeSpeed = Sim.Office.GetInt("speed", 1);
            Sim.Office["speed"] = speed;
            Refresh();
        }

        public override void Team(Transform outRoot)
        {
            if (Sim.HiringWindowClosed())
                Body(outRoot, Tx("Kadro bu dönem için ayrıldı. Yeni işe alımlar dönemler arasında açılır.", "This roster is committed. Recruitment reopens between periods."));
            foreach (var key in new[] { "systems", "dev", "support", "network", "sales" })
            {
                var rkey = key;
                var n = Sim.NextCandidateIndex(rkey);
                Row(outRoot, HrUi.Role(this, rkey), Sim.CountRole(rkey).ToString());
                for (var i = 0; i < 3; i++)
                {
                    var opt = i;
                    var e = Hiring.Candidate(rkey, n, opt);
                    var caption = string.Format(Tx("İşe al   {0}   {1} yıl   ×{2:F2}   ${3}/gün   ·   ${4}", "Hire   {0}   {1} years   ×{2:F2}   ${3}/day   ·   ${4}"),
                        e.GetString("name", ""), e.GetInt("years", 1), e.GetDouble("rate", 1.0), e.GetInt("wage", 0), e.GetInt("fee", 0));
                    var b = UiHelpers.CreateButton($"Hire_{rkey}_{opt}", outRoot, caption, () => ManagementMenu.HirePerson(this, rkey, opt, n));
                    MenuStyle071.Paint(b, false);
                    b.interactable = Sim.Cash >= e.GetInt("fee", 0) && !Sim.HiringWindowClosed();
                }
            }
            StageActions(outRoot, true);
        }

        public override void StageActions(Transform outRoot, bool onlyTeam)
        {
            if (Sim.Phase > 8)
            {
                if (!onlyTeam) ManagementMenu.PeriodCard(this, outRoot, true);
                if (onlyTeam) GuidedCrewUi.Draw(this, outRoot);
                base.StageActions(outRoot, onlyTeam);
                return;
            }
            if (Sim.Phase == 0 && !onlyTeam) { OpeningJobs(outRoot); return; }
            Body(outRoot, Sim.Headline);
            var b = UiHelpers.CreateButton("ContinueOffice", outRoot, Tx("Ofiste devam et", "Continue in the office"), () => Nav("play"));
            MenuStyle071.Paint(b, true);
        }

        public override string OfferTerms(int index) => OfficeHudRef.TermsLabel(this, "client", index);

        public override void AcceptJob(int i)
        {
            if (Sim.Phase != 0 || Sim.Office.GetDouble("minute", 540.0) >= OfficeClock.CloseFor(Sim.State)) return;
            if (Stage == "company") Nav("play");
            if (Sim.Founder.Count > 0 && UsableDesk("") == "" && !HasProjectStaff())
            {
                NotifyOffice(Tx("İş almadan önce B ile masa ve PC kur.", "Press B to install a desk and PC before accepting work."));
                Refresh();
                return;
            }
            Sim.Offer(i);
            Order("client");
        }

        public void Order(string job)
        {
            if (!OfficeClock.Start(Sim.State, job)) { Refresh(); return; }
            if (HasProjectStaff() && (job == "client" || job == "custom" || job == "product"))
            {
                NotifyOffice(Tx("Ekip işi üstlendi. Katılmak için boş bir PC seç.", "Team assigned. Select a free PC to join in."));
                Refresh();
            }
            else StartSceneWork(WorkingDesk);
        }

        public bool HasProjectStaff()
        {
            if (Crew == null || Sim.Phase > 8) return false;
            Crew.Sync(Sim, Stage == "play" || Stage == "pause" || Stage == "company");
            for (var i = 0; i < Crew.Members.Count; i++)
            {
                if (Crew.Members[i].Count > 0 && Crew.Members[i].GetString("role", "") != "sales"
                    && i < Crew.Seats.Count && IsFinite(Crew.Seats[i]) && Crew.DutyFor(i) != "off")
                    return true;
            }
            return false;
        }

        public string UsableDesk(string preferred)
        {
            var fallback = "";
            foreach (var raw in Data().GetDict("items").Values)
            {
                if (raw is Dictionary<string, object> item && item.GetString("kind", "") == "pc")
                {
                    var dId = item.GetString("desk", "");
                    if (OfficeClock.FounderStationFree(Sim.State, dId))
                    {
                        if (dId == preferred) return preferred;
                        fallback = dId;
                    }
                }
            }
            return fallback;
        }

        public override void Confirmation()
        {
            if (ConfirmAction.StartsWith("hr_")) { HrUi.Review(this); return; }
            if (ConfirmAction == "overtime")
            {
                var q = OfficeClock.OvertimeQuote(Sim.State);
                var shield = UiHelpers.CreatePanel("OvertimeShield", Paper, new Color(0.12f, 0.16f, 0.23f, 0.40f));
                MenuStyle071.Place(shield, 0, 0, 1280, 720);
                var card = MenuStyle071.Surface(Paper, 332, 222, 616, 272);
                Put(Tx("Fazla mesaiyi onayla?", "Authorize overtime?"), 24, 20, 562, 42, 27, MenuStyle071.Ink, card);
                var period = q.GetString("kind", "") == "weekend" ? Tx("Bugün 18:00'e kadar", "Today until 18:00") : Tx("Bugün 18:00–20:00", "Today 18:00–20:00");
                Put($"{period}   ·   {string.Format(Tx("{0} çalışan", "{0} staff"), q.GetInt("count", 0))}", 24, 78, 558, 34, 18, MenuStyle071.Ink, card);
                Put(string.Format(Tx("Prim ${0} · Kişi başı enerji −{1}, stres +{2}", "Premium ${0} · Per worker: energy −{1}, stress +{2}"),
                    q.GetInt("premium", 0), q.GetInt("energy", 0), q.GetInt("stress", 0)), 24, 119, 565, 44, 18, MenuStyle071.Gold, card);
                Btn("Cancel", Tx("Vazgeç", "Cancel"), () => ConfirmAsk(""), 24, 191, 257, 48, true, card);
                Btn("Confirm", Tx("Fazla mesaiyi onayla", "Authorize overtime"), ConfirmYes, 305, 191, 280, 48, false, card);
                return;
            }
            if (ConfirmAction == "cancel_job")
            {
                var shield = UiHelpers.CreatePanel("CancelJobShield", Paper, new Color(0.12f, 0.16f, 0.23f, 0.40f));
                MenuStyle071.Place(shield, 0, 0, 1280, 720);
                var card = MenuStyle071.Surface(Paper, 353, 235, 574, 245);
                var charge = OfficeClock.Penalty(Sim.State);
                Put(Tx("İşi iptal et?", "Cancel this job?"), 25, 22, 520, 40, 27, MenuStyle071.Ink, card);
                var cost = $"−${Mathf.Min(charge, Sim.Cash)}" + (charge > Sim.Cash ? Tx(" ve −5 güven", " and −5 trust") : "");
                Put(Tx("İlerleme silinecek. Kesinti ", "Progress will be lost. Penalty ") + cost, 25, 85, 528, 43, 18, MenuStyle071.Gold, card);
                Btn("Cancel", Tx("İşe dön", "Keep job"), () => ConfirmAsk(""), 25, 164, 245, 48, true, card);
                Btn("Confirm", Tx("İptali onayla", "Confirm cancellation"), ConfirmYes, 286, 164, 260, 48, false, card);
                return;
            }
            if (ConfirmAction == "cancel_project")
            {
                Ca("cancel");
                ConfirmAction = "";
                return;
            }
            base.Confirmation();
        }

        public override void ConfirmYes()
        {
            if (ConfirmAction.StartsWith("hr_")) { HrUi.Commit(this); return; }
            if (ConfirmAction == "overtime")
            {
                ConfirmAction = "";
                if (OfficeClock.AuthorizeOvertime(Sim.State)) { Crew?.Sync(Sim, true); Nav("play"); }
                else Refresh();
                return;
            }
            if (ConfirmAction == "cancel_job")
            {
                ConfirmAction = "";
                if (OfficeClock.Cancel(Sim.State)) { StopDesk(); NotifyOffice(Tx("Sözleşme iptal edildi", "Contract cancelled")); }
                Refresh();
                return;
            }
            base.ConfirmYes();
        }

        public void StartSceneWork(string id = "")
        {
            if (SceneWork || Working) return;
            if (Walk) ToggleStudioCam();
            StopDesk();
            WorkingDesk = id;
            SelectedItem = "";
            if (Sim.Phase <= 8)
            {
                if (Sim.Office.GetString("job", "") == "" || Sim.Office.GetDouble("minute", 540.0) >= OfficeClock.CloseFor(Sim.State))
                {
                    NotifyOffice(Tx("Yönetim → İşler bölümünden iş seç.", "Choose work in Manage → Jobs."));
                    Refresh();
                    return;
                }
            }
            else if (Sim.Continued.Count == 0 || Sim.Continued.GetDict("project").Count == 0)
            {
                Section(0);
                return;
            }
            var target = new Vector3(-1.53f, 0f, -0.34f);
            if (id == "" && Data().GetDict("items").ContainsKey("legacy_desk")) id = "legacy_desk";
            if (Unified() || Sim.Founder.Count > 0 || Data().GetDict("items").GetDict(id).ContainsKey("worker"))
            {
                id = UsableDesk(id);
                if (id == "")
                {
                    NotifyOffice(Tx("B ile boş bir istasyon kur veya atamayı kaldır.", "Use B to build a free station or unassign one."));
                    Refresh();
                    return;
                }
                WorkingDesk = id;
            }
            Toast = "";
            Go(target, SceneJob, Tx("Masaya yol kapalı", "Desk is not reachable"));
            if (Arrival != null) ApproachingDesk = WorkingDesk;
            Refresh();
        }

        private void SceneJob()
        {
            ApproachingDesk = "";
            SceneWork = true;
            PoseTime = 0.65f;
            FounderAnimator?.Play("Sit");
            Refresh();
        }

        public override void Finance(Transform outRoot)
        {
            if (Sim.Phase == 9) FinancePanel.Draw(this, outRoot);
            Row(outRoot, Tx("Ödenmemiş yükümlülükler", "Outstanding obligations"), $"${Sim.WageBalance()}");
            if (Sim.Phase <= 9)
            {
                var hist = Sim.Office.GetDict("history");
                Row(outRoot, Tx("Danışmanlık teslimleri", "Consulting deliveries"), (hist.GetInt("clients", 0) + hist.GetInt("custom", 0)).ToString());
                Row(outRoot, Tx("Danışmanlık tahsilatı", "Consulting receipts"), $"${hist.GetInt("revenue", 0)}");
            }
            base.Finance(outRoot);
        }

        public void CoffeeBusy()
        {
            NotifyOffice(Tx("Kahve makinesi meşgul. Biraz sonra dene.", "Coffee station is busy. Try again shortly."));
            Refresh();
        }

        public void TickOffice(float delta)
        {
            if (Stage != "play" || Building || ScenarioPending()) return;
            var live = Sim.Phase <= 8;
            if (live && Sim.Office.GetInt("speed", 1) == 0) return;
            if (Sim.Phase == 7 || Sim.Office.ContainsKey("night"))
            {
                var beforePhase = Sim.Phase;
                var beforeStatus = Sim.Office.GetDict("night").GetString("status", "");
                OfficeClock.Advance(Sim.State, delta, false);
                CalendarLight();
                if (Sim.Phase != beforePhase || Sim.Office.GetDict("night").GetString("status", "") != beforeStatus) Refresh();
                OfficeHudRef.UpdateValues(this);
                return;
            }
            if (PoseTime > 0f)
            {
                PoseTime -= delta;
                if (PoseTime <= 0f)
                {
                    if (GettingUp) StopDesk();
                    else { Working = true; FounderAnimator?.Play("Work"); }
                    Refresh();
                }
            }
            if (!live)
            {
                if (Working)
                {
                    if (!Sim.CompanyAction("work")) NotifyOffice(Word(Sim.CompanyReason("work")));
                    StopDesk();
                    Refresh();
                }
                return;
            }
            var d = Sim.Office;
            var before = d.GetDouble("minute", 540.0);
            var job = d.GetString("job", "");
            var tick = Crew != null
                ? Crew.AdvanceOffice(Sim, delta, Working, 1.0, WorkingDesk)
                : new Dictionary<string, object> { ["minutes"] = OfficeClock.Advance(Sim.State, delta, Working, 1.0, WorkingDesk), ["changed"] = false };
            CalendarLight();
            if (Sim.Phase == 8) OfficeClock.Sync(Sim.State);
            if (CoffeeTime > 0f)
            {
                CoffeeTime -= (float)tick.GetDouble("minutes", 0.0);
                if (CoffeeTime <= 0f)
                {
                    OfficeClock.FounderRest(Sim.State);
                    ReleaseCoffee();
                    if (d.GetString("job", "") != "" && d.GetDouble("minute", 540.0) < OfficeClock.CloseFor(Sim.State))
                        StartSceneWork(WorkingDesk);
                    else FounderAnimator?.Play("Idle");
                }
            }
            var changed = tick.GetBool("changed", false) || (job != "" && d.GetString("job", "") == "")
                || (before < OfficeClock.CloseFor(Sim.State) && d.GetDouble("minute", 540.0) >= OfficeClock.CloseFor(Sim.State));
            if (changed) Refresh();
            OfficeHudRef.UpdateValues(this);
        }

        public void CalendarLight()
        {
            if (SunLight == null) return;
            var minute = (float)Sim.Office.GetDouble("minute", 540.0);
            var t = ((minute % 1440f) + 1440f) % 1440f;
            Courtyard?.SetTime(t);
            if (Sim.Phase == 7 || t > OfficeClock.Close)
            {
                var dark = Mathf.Clamp01((minute - (float)OfficeClock.Close) / 180f) * Mathf.Clamp01(((float)OfficeClock.Sunrise - minute) / 150f);
                ColorUtility.TryParseHtmlString("#efd2b3", out var c1);
                ColorUtility.TryParseHtmlString("#91abed", out var c2);
                SunLight.color = Color.Lerp(c1, c2, dark);
                SunLight.intensity = Mathf.Lerp(0.34f, 0.13f, dark);
            }
            else
            {
                var daylight = Mathf.Sin(Mathf.PI * (t - (float)OfficeClock.Open) / ((float)OfficeClock.Close - (float)OfficeClock.Open));
                ColorUtility.TryParseHtmlString(t > 940f ? "#f1ddc9" : "#dce4df", out var c1);
                ColorUtility.TryParseHtmlString(t > 940f ? "#f7f2df" : "#faf0dc", out var c2);
                SunLight.color = Color.Lerp(c1, c2, daylight);
                SunLight.intensity = Evening ? 0.28f : (0.48f + 0.27f * daylight);
            }
            OfficeStyle.ApplyLighting(gameObject, Sim.OfficeStyle, true, SunLight, DeskAccent, RackAccent, Courtyard);
        }

        public bool EquipmentFault() => Sim.Hosts.Count > 0 ? Sim.Hosts.GetBool("base_fault", false) : Sim.Management.GetString("mode", "") == "fault";
        public bool EquipmentOn() => Sim.Hosts.Count > 0 ? Sim.Hosts.GetBool("base_on", false) : (Sim.Management.Count > 0 && (Sim.Management.GetString("mode", "") == "normal" || Sim.Management.GetString("mode", "") == "repaired"));

        public override void Refresh()
        {
            if (Paper != null && Stage == "play" && Sim.Phase <= 8) Render();
            else base.Refresh();
        }

        public override void Render()
        {
            if (Stage != "create" && CreationCam != null) CreationCam.enabled = false;
            if (!FeedbackLoading && !InitializingProfile && PlayingSession && Stage != "title" && Stage != "create")
                CompanyMilestones.Advance(Sim.State);
            if (Sim.Phase <= 9) OfficeClock.Ensure(Sim.State);
            if (!InitializingProfile && PlayingSession && Stage != "title" && Stage != "create") Sim.EnsureLayoutScope();
            Crew?.Sync(Sim, Stage == "play" || Stage == "pause" || Stage == "company");
            if (FounderAnimator != null)
                FounderAnimator.speed = ((Stage != "play" && Stage != "title") || (Stage == "play" && Sim.Phase <= 8 && (Building || Sim.Office.GetInt("speed", 1) == 0))) ? 0f : 1f;

            base.Render();
            if (Stage == "slots") SlotsPage();
            if (Sim.Phase <= 8 && (Stage == "play" || Stage == "company" || Stage == "pause")) CalendarLight();
            if (Stage == "create") FounderSetup.Draw(this);
            SyncStudio();
            if (PlayingSession && !InitializingProfile && (Stage == "play" || Stage == "company") && !LaunchPending() && !EventPending())
                StartingScenarios.Evaluate(Sim.State);
            SyncLiveFeedback();
            if (BankruptcyPending()) BankruptcyOverlay.Draw(this);
            else if (ScenarioPending()) ScenarioPanel.Result(this);
            else if (LaunchPending()) ProductPortfolioPanel.Launch(this);
            else if (EventPending()) CompanyEventCard.Draw(this);
            else if (CrisisDrawerOpen) CrisisBanner.DrawOverlay(this);
        }

        public void SyncStudio()
        {
            if (StudioSet == null) return;
            StudioSet.gameObject.SetActive(Stage != "title" && Stage != "slots" && Stage != "settings" && Stage != "create");
            var d = Data();
            var isEmptyLot = (Stage == "play" || Stage == "pause" || Stage == "company") && d.GetBool("empty_lot", false);
            if (Courtyard != null) Courtyard.SyncEmptyLot(isEmptyLot);
            var showStarter = !isEmptyLot;
            if (StarterProps != null)
                foreach (var go in StarterProps) if (go != null) go.SetActive(showStarter);
            if (DeskGeometry != null)
                foreach (var go in DeskGeometry) if (go != null) go.SetActive(showStarter);
            if (RackGeometry != null)
                foreach (var go in RackGeometry) if (go != null) go.SetActive(showStarter);
            if (OfficeChair != null) OfficeChair.SetActive(showStarter);
            if (GearScene != null) GearScene.gameObject.SetActive(showStarter);
            if (DeskAccent != null) DeskAccent.enabled = showStarter;
            if (RackAccent != null) RackAccent.enabled = showStarter;

            var key = $"{d.GetDict("items").Count}:{d.GetDict("rooms").Count}:{d.GetDict("walls").Count}:{d.GetDict("floors").Count}:{isEmptyLot}:{Walk}:{Unified()}:{SelectedItem}:{SelectedRoom}";
            if (key != SiteKey)
            {
                SiteKey = key;
                StudioSet.Draw(d, Walk, SelectedItem);
            }
            StudioSet.Signals(d, Person != null ? Person.transform.position : Vector3.zero);
            if (Building && Stage == "play")
                StudioSet.Preview(d, Candidate, PlacementReason() == "", true);
            var skey = string.Join("|", Sim.OfficeStyle.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}"));
            if (skey != _lastStyleKey) ApplyOfficeStyle();
        }

        public override void Hud()
        {
            if (Sim.Phase <= 8) OfficeHudRef.Top(this);
            if (!Building) OfficeHudRef.Dock(this);
            else DrawBuildBar();
            OfficeHudRef.Alerts(this);
            if (OfficeHudRef.NotificationsOpened) { OfficeHudRef.DrawDrawer(this); return; }
            if (Building && StyleOpen) StylePanel.Draw(this);
            else if (!Building && Data().GetDict("items").ContainsKey(SelectedItem))
            {
                var kind = Data().GetDict("items").GetDict(SelectedItem).GetString("kind", "");
                if (kind == "rack" || kind == "ac") PhysicalPlantUi.Draw(this, SelectedItem);
            }
            if (!Building && ConfirmAction == "" && Quick.Active()) Quick.Draw(this);
        }

        private void DrawBuildBar()
        {
            var bar = MenuStyle071.Surface(Paper, 18, 566, 1244, 138, MenuStyle071.GlassSheet);
            bar.name = "BuildToolbar";

            // Top row: contextual tools matching Godot 04_build_empty_lot.png
            (string id, string label)[] tools = BuildCategory switch
            {
                1 => new[] { ("station", Tx("İstasyon $175", "Station $175")), ("desk", Tx("Masa $105", "Desk $105")), ("pc", Tx("PC $70", "PC $70")), ("chair", Tx("Koltuk $55", "Chair $55")), ("lamp", Tx("Lamba $35", "Lamp $35")) },
                2 => new[] { ("rack", Tx("Rack $420", "Rack $420")), ("ac", Tx("Klima $260", "AC $260")), ("coffee", Tx("Kahve $120", "Coffee $120")), ("plant", Tx("Bitki $45", "Plant $45")), ("sofa", Tx("Kanepe $180", "Sofa $180")) },
                3 => new[] { ("select", Tx("Seç", "Select")), ("move", Tx("Taşı", "Move")), ("style", Tx("Stil", "Style")) },
                4 => new[] { ("bulldoze", Tx("Sil", "Bulldoze")), ("undo", Tx("Geri Al", "Undo")) },
                _ => new[] { ("box_room", Tx("Oda Çiz", "Draw Room")), ("free_wall", Tx("Duvar", "Wall")), ("free_door", Tx("Kapı", "Door")), ("free_window", Tx("Pencere", "Window")), ("floor_paint", Tx("Zemin", "Floor")) },
            };

            int tx = 14;
            int toolW = tools.Length >= 5 ? 172 : 190;
            for (int i = 0; i < tools.Length; i++)
            {
                var tid = tools[i].id;
                Btn($"Tool_{tid}", tools[i].label, () =>
                {
                    if (tid == "style") { StyleOpen = !StyleOpen; Refresh(); }
                    else if (tid == "undo") { UndoBuild(); }
                    else ChooseTool(tid);
                }, tx, 12, toolW, 40, tid == "style" ? StyleOpen : Tool == tid, bar);
                tx += toolW + 8;
            }
            Btn("RotateTool", Tx("↻ R", "↻ R"), RotatePlacement, 922, 12, 82, 40, false, bar);
            Btn("CancelTool", Tx("İptal", "Cancel"), () => ClearDesign(true), 1012, 12, 102, 40, false, bar);
            Btn("ConfirmTool", Tx("Onayla", "Confirm"), ConfirmLayout, 1122, 12, 108, 40, Candidate.Count > 0, bar);

            // Bottom row: exact Godot 5 categories + Exit [B]
            string[] cats =
            {
                Tx("Yapı", "Build"),
                Tx("İstasyon", "Station"),
                Tx("Ekipman", "Equipment"),
                Tx("Araçlar", "Tools"),
                Tx("Sil", "Remove"),
            };
            int cx = 14;
            for (int i = 0; i < cats.Length; i++)
            {
                int idx = i;
                Btn($"BuildCat{i}", cats[i], () => { BuildCategory = idx; Refresh(); }, cx, 60, 146, 38, BuildCategory == i, bar);
                cx += 154;
            }
            Btn("StyleBtn", Tx("Stil", "Style"), () => { StyleOpen = !StyleOpen; Refresh(); }, 942, 60, 124, 38, StyleOpen, bar);
            Btn("ExitBuild", Tx("Çık [B]", "Exit [B]"), ToggleBuild, 1076, 60, 154, 38, false, bar);

            Put(Tx("1. Zemin Döşe  →  2. Duvar & Kapı Kur  →  3. Masa Koy   |   Sağ tık / Sürükle: Kaydır · Tekerlek: Yakınlaştır",
                "1. Lay Floor  →  2. Build Walls & Door  →  3. Place Desk   |   Right click / Drag: Pan · Wheel: Zoom"),
                14, 106, 1100, 24, 13, MenuStyle071.Muted, bar);
        }

        public void UpdateStudioContext(string reason = "?")
        {
            var why = reason == "?" ? PlacementReason() : reason;
            StudioNote = why != "" ? TextReason(why) : StudioNote;
        }

        public void RefreshArea()
        {
            AreaReport = StationTemplates.Preview(Data(), Candidate, Sim.Cash);
            UpdateStudioContext(AreaReport.GetString("reason", ""));
        }

        public string TextReason(string k)
        {
            switch (k)
            {
                case "slot_taken": return Tx("Bu saat ayrılmış; hibrit takvimden düzenle.", "This time is reserved; edit the shared calendar.");
                case "person_booked": return Tx("Çalışanın bu saatte başka bir masası var.", "This employee has another desk at that time.");
                case "cash": return Tx("Bakiye yetersiz; hiçbiri satın alınmaz.", "Insufficient cash; nothing is purchased.");
                case "bounds": return Tx("Ofis inşa alanı dışında", "Outside the office build area");
                case "occupied": return Tx("Alan dolu", "Space occupied");
                case "founder_here": return Tx("Kurucu alanda; önce dışarı çık", "Move the founder out of this space");
                case "worker_here": return Tx("Burada çalışan var", "Employee in the way");
                case "no_desk_route": return Tx("Masaya yürüyüş yolu kapalı", "No walkable approach to a desk");
                case "no_door_route": return Tx("Koridordan kapıya yol kapalı", "No route from corridor to door");
                case "needs_room": return Tx("Önce kapılı teknik oda", "Build a server room first");
                case "needs_wall": return Tx("Duvara monte edilmeli", "Must be mounted on a wall");
                case "doorway": return Tx("Kapının önü açık kalmalı", "Keep the doorway clear");
                default: return Word(k);
            }
        }

        public string ProductName(string k)
        {
            switch (k)
            {
                case "ops_kiosk": return Tx("Operasyon kiosku", "Operations kiosk");
                case "project_board": return Tx("Proje panosu", "Project board");
                case "sofa": return Tx("Dinlenme koltuğu", "Lounge sofa");
                case "snack": return Tx("Atıştırmalık & su", "Snacks & water");
                case "meeting": return Tx("Toplantı masası", "Meeting table");
                case "chair": return Tx("Sandalye", "Chair");
                case "monitor": return Tx("Monitör", "Monitor");
                case "headset": return Tx("Kulaklık", "Headset");
                case "lamp": return Tx("Lamba", "Lamp");
                case "plant": return Tx("Bitki", "Plant");
                case "desk": return Tx("Masa", "Desk");
                case "pc": return Tx("PC", "PC");
                case "coffee": return Tx("Kahve", "Coffee");
                case "rack": return Tx("Rack", "Rack");
                case "ac": return Tx("Klima", "AC");
                default: return k;
            }
        }
    }
}
