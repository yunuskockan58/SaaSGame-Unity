using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
using SysVector2 = System.Numerics.Vector2;
using SysVector3 = System.Numerics.Vector3;
using CoreV2Int = SaaSGame.Core.Vector2Int;
using CoreInt2 = SaaSGame.Core.Int2;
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
    public class Menu080 : Menu071
    {
        public static readonly string[][] BuildGroups =
        {
            new[] { "box_room", "free_wall", "free_door", "free_window", "floor_paint" },
            new[] { "station", "parts" },
            new[] { "rack", "ac", "coffee", "snack", "kitchen", "toilet", "sofa", "meeting" },
            new[] { "select", "copy_bp", "place_bp" },
            new[] { "painting", "rug", "bookshelf", "plant", "floor_lamp", "wall_lamp" },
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

        private static readonly Regex MarkerD = new Regex("%d", RegexOptions.Compiled);

        [NonSerialized] public OfficeCamera Orbit = new OfficeCamera();
        public int Tier = 0;
        [NonSerialized] public WorkstationMenu Station = new WorkstationMenu();
        public string AreaName = "";
        public Vector2Int AreaStart;
        public bool AreaDrag = false;
        [NonSerialized] public Dictionary<string, object> AreaReport = new Dictionary<string, object>();
        [NonSerialized] public Dictionary<string, object> BlueprintClip = new Dictionary<string, object>();
        public string DepotId = "";
        public bool DepotUpgrade = false;
        public Vector2 DragAnchor = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        public bool MovingDrag = false;
        public Camera CreationCam;
        public string LookKey = "none";

        public OfficeCrew Crew;
        [NonSerialized] public OfficeHud OfficeHudRef = new OfficeHud();
        [NonSerialized] public QuickInspector Quick = new QuickInspector();
        [NonSerialized] public ProductSetup ProductSetup = new ProductSetup();
        [NonSerialized] public GarageLaunch Garage = new GarageLaunch();
        [NonSerialized] public BigLaunch Launch = new BigLaunch();
        public int BuildCategory = 0;
        [NonSerialized] public OfficeManagement ManagementMenu = new OfficeManagement();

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
        [NonSerialized] public Dictionary<string, object> Candidate = new Dictionary<string, object>();
        public Vector2Int FirstCorner = new Vector2Int(-1, -1);
        public bool RoomSecondCorner = false;
        public string RoomDoorSide = "north";
        public string FreeWallKind = "server";
        public string FreeWallType = "office_std";
        public string FreeDoorType = "wood";
        /// <summary>How many wall pieces one click with the window tool opens.</summary>
        public int WindowSpan = 3;
        private static readonly int[] WindowSpans = { 1, 3, 5 };
        [NonSerialized] private readonly List<Dictionary<string, object>> _buildUndoStack = new List<Dictionary<string, object>>();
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
        [NonSerialized] public List<object> BulldozeFloors = new List<object>();
        public List<string> BulldozeItems = new List<string>();
        public bool BulldozeDrag = false;
        public Vector2Int BulldozeDragStart = new Vector2Int(-1, -1);
        public bool BulldozeDragMoved = false;

        public Vector2Int CursorCell = new Vector2Int(-1, -1);
        public int RotationSlot = 0;
        public string StudioNote = "";
        public List<Vector3> Route = new List<Vector3>();
        public int MotionTicket = 0;
        [NonSerialized] public Action Arrival;
        public bool SceneWork = false;
        public bool SceneWalk = false;
        public bool HeatmapEnabled = false;
        public string WorkingDesk = "";
        public string ApproachingDesk = "";
        public string SiteKey = "";
        public string InspectedFixture = "";
        public bool InitializingProfile = false;
        public float ViewPitch = -0.11f;
        [NonSerialized] private Dictionary<string, object> _savedCam = new Dictionary<string, object>();

        public OfficeCourtyard Courtyard;
        public GameObject FoundersCup;
        public LiveFeedback LiveFeedbackRef;
        public OfficeAudio OfficeAudioRef;
        public bool FeedbackLoading = false;

        public string SlotConfirmation = "";
        public int SlotTarget = 0;
        public string SlotNotice = "";

        public bool EventHidden = false;
        public string EventSeen = "";
        public bool CrisisDrawerOpen = false;
        private int _insolvencyRecoveredSeen = 0;
        private int _insolvencyResignedSeen = 0;

        [NonSerialized] private Vector2 _lastPointerPos = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

        private static Vector2 InfVec2() => new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        private static Vector3 InfVec() => new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        private static bool IsFinite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        private static bool IsFinite(Vector2 v) => float.IsFinite(v.x) && float.IsFinite(v.y);
        private static SysVector3 ToSys(Vector3 v) => new SysVector3(v.x, v.y, v.z);
        private static Vector3 ToUnity(SysVector3 v) => new Vector3(v.X, v.Y, v.Z);
        private static CoreV2Int ToCoreV2i(Vector2Int v) => new CoreV2Int(v.x, v.y);
        private static CoreInt2 ToCoreInt2(Vector2Int v) => new CoreInt2(v.x, v.y);
        private static Vector2Int ToUnityV2i(CoreV2Int v) => new Vector2Int(v.X, v.Y);

        private static string FmtD(string fmt, params int[] args)
        {
            if (string.IsNullOrEmpty(fmt)) return "";
            var idx = 0;
            return MarkerD.Replace(fmt, _ => idx < args.Length ? args[idx++].ToString() : "0");
        }

        private bool IsAnyDropdownExpanded()
        {
            if (Paper == null) return false;
            foreach (var dd in Paper.GetComponentsInChildren<TMP_Dropdown>(true))
            {
                if (dd != null && dd.IsExpanded) return true;
            }
            return false;
        }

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

            if (FounderAnimator != null && FounderAnimator.runtimeAnimatorController == null)
            {
                var ctrl = Resources.Load<RuntimeAnimatorController>("kurucu_03/FounderController");
                if (ctrl != null) FounderAnimator.runtimeAnimatorController = ctrl;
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
            OfficeHudRef.BindLiveFeedback(LiveFeedbackRef);

            var audioGo = new GameObject("OfficeAudio");
            audioGo.transform.SetParent(transform, false);
            OfficeAudioRef = audioGo.AddComponent<OfficeAudio>();

            Refresh();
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
                        var c = StudioLayout.Ground(new SysVector2(r.Position.X + r.Size.X * 0.5f, r.Position.Y + r.Size.Y * 0.5f));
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
                    RetiredEquipment.Clear(incoming);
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
                ManagementMenu.DrawerOpen = false;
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
                    SyncWallView(false);
                }
                else
                {
                    FrameOffice();
                }
            }
        }

        /// <summary>Lowers the walls between the camera and the rooms.</summary>
        public void SyncWallView(bool pov)
        {
            if (IsoCamera == null) return;
            var at = IsoCamera.transform.position;
            if (Courtyard != null && Courtyard.BackScreen != null) Courtyard.SetView(pov, at, Orbit.Center);
            if (StudioSet != null) StudioSet.SetWallView(pov, WallView.ToCamera(at, Orbit.Center));
        }

        /// <summary>Near walls lowered, all walls standing, all walls lowered.</summary>
        public void CycleWalls()
        {
            WallView.Mode = (WallMode)(((int)WallView.Mode + 1) % 3);
            SyncWallView(Walk);
            Refresh();
        }

        public void FrameOffice()
        {
            var d = Data();
            if (Sim.Founder.Count == 0 && !Building && Sim.Phase <= 9 && d.GetInt("next", 1) == 1
                && d.GetList("room").Count == 0 && Person != null && Person.transform.position.z < 3.0f)
            {
                Orbit.ConfigureIso(IsoCamera, new Vector3(0f, 0.25f, 0.40f), 10.5f, 45f, 36f);
                SetActiveCamera(IsoCamera);
                SyncWallView(false);
                return;
            }
            if (d.GetBool("empty_lot", false))
            {
                var r = StudioLayout.EMPTY_LOT_RECT;
                var c = StudioLayout.Ground(new SysVector2(r.Position.X + r.Size.X * 0.5f, r.Position.Y + r.Size.Y * 0.5f));
                Orbit.ConfigureIso(IsoCamera, new Vector3(c.X, 0.0f, c.Z), Building ? 14.5f : 12.5f, 45f, 36f);
                SetActiveCamera(IsoCamera);
                SyncWallView(false);
                return;
            }
            var focus = new Vector3(0.45f, 0.20f, Building ? 3.15f : 2.75f);
            Orbit.ConfigureIso(IsoCamera, focus, Building ? 15.2f : 13.5f, 45f, 36f);
            SetActiveCamera(IsoCamera);
            SyncWallView(false);
        }

        public void ClearDesign(bool full = false)
        {
            DragAnchor = InfVec2();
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

        /// <summary>The player's product name in place of the old fixed one.</summary>
        public string Own(string text) => ProductIdentity.Fill(Sim.State, text);

        /// <summary>The product setup, the garage launch or a launch report is on screen; the office clock waits.</summary>
        public bool LaunchPending() => (Stage == "play" || Stage == "company")
            && (ProductSetup.IsOpen(this) || Garage.Active(this) || Launch.Active(this) || ProductPortfolio.Pending(Sim.State).Count > 0);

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
            RetiredEquipment.Clear(incoming);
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
                    var ok = ChapterSave.SaveFrom(Sim.State, ChapterSave.DefaultPath, false, true);
                    NotifyOffice(ok ? Tx("Kaydedildi", "Saved") : Tx("Kayıt başarısız", "Save failed"));
                    InputHandled = true;
                }
                else if (Input.GetKeyDown(KeyCode.F9) && ValidSave())
                {
                    ResumeSlot();
                    InputHandled = true;
                }
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                {
                    ContinueScenario();
                    InputHandled = true;
                }
                else if (Input.anyKeyDown)
                {
                    InputHandled = true;
                }
                return;
            }
            if (ProductSetup.IsOpen(this) || Garage.Active(this) || Launch.Active(this))
            {
                if (ProductSetup.IsOpen(this)) ProductSetup.Keys(this);
                else if (Launch.Active(this)) Launch.Keys(this);
                else Garage.Keys(this);
                InputHandled = true;
                return;
            }
            if (LaunchPending() && !Input.GetKeyDown(KeyCode.F5) && !Input.GetKeyDown(KeyCode.F9))
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                {
                    ContinueLaunch();
                    InputHandled = true;
                }
                else if (Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                {
                    InputHandled = true;
                }
                return;
            }
            if (EventPending() && !Input.GetKeyDown(KeyCode.F5) && !Input.GetKeyDown(KeyCode.F9))
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (EventHidden) Nav("pause");
                    else ToggleEvent();
                    InputHandled = true;
                    return;
                }
                if (Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                {
                    InputHandled = true;
                    return;
                }
            }

            var keyBlocking = IsInputFieldFocused() || IsAnyDropdownExpanded();
            var backKey = !keyBlocking && Input.GetKeyDown(KeyCode.Escape);
            var backMouse = Input.GetMouseButtonDown(1);

            if ((backKey || backMouse) && Stage == "play" && OfficeHudRef.NotificationsOpened)
            {
                OfficeHudRef.ToggleNotifications(this);
                InputHandled = true;
                return;
            }
            if ((backKey || backMouse) && Stage == "slots")
            {
                if (SlotConfirmation != "") SlotAction("cancel", SlotTarget);
                else Nav(StageBack);
                InputHandled = true;
                return;
            }
            if ((backKey || backMouse) && ConfirmAction != "")
            {
                ConfirmAsk("");
                InputHandled = true;
                return;
            }
            if ((backKey || backMouse) && Stage == "company")
            {
                if (!ManagementMenu.Back(this)) Nav("play");
                InputHandled = true;
                return;
            }
            if ((backKey || backMouse) && Stage == "play" && !Building && Quick.Active())
            {
                Quick.Close(this);
                InputHandled = true;
                return;
            }
            if ((backKey || (backMouse && Walk)) && Stage == "play" && Building)
            {
                if (StyleOpen) StyleOpen = false;
                else if (Candidate.Count == 0 && FirstCorner.x == -1 && !AreaDrag) ClearDesign(true);
                else ClearDesign();
                Refresh();
                InputHandled = true;
                return;
            }
            if (!keyBlocking && Input.GetKeyDown(KeyCode.Tab) && (Stage == "play" || Stage == "company") && ConfirmAction == "")
            {
                if (Stage == "play") Section(Area);
                else ManagementMenu.CycleSection(this, (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ? -1 : 1);
                InputHandled = true;
                return;
            }

            // Capture left-mouse release even when pointer finishes over a HUD control.
            if (Stage == "play" && Building && Input.GetMouseButtonUp(0))
            {
                var mp = (Vector2)Input.mousePosition;
                if (AreaDrag && (Tool == "area" || Tool == "copy_bp"))
                {
                    PointDesign(mp);
                    AreaDrag = false;
                    if (Tool == "copy_bp") FinishCopyBp();
                    else
                    {
                        Pinned = Candidate.Count > 0;
                        UpdateStudioContext();
                    }
                    InputHandled = true;
                    return;
                }
                if (BoxRoomDrag && Tool == "box_room")
                {
                    PointDesign(mp);
                    BoxRoomDrag = false;
                    BoxRoomStart = new Vector2Int(-1, -1);
                    Pinned = Candidate.Count > 0;
                    if (Pinned && PlacementReason() == "") ConfirmLayout();
                    else UpdateStudioContext();
                    InputHandled = true;
                    return;
                }
                if (WallDrag && Tool == "free_wall")
                {
                    PointDesign(mp);
                    WallDrag = false;
                    WallDragStartWorld = InfVec();
                    WallDragStartEdge = "";
                    Pinned = Candidate.Count > 0;
                    if (Pinned && PlacementReason() == "") ConfirmLayout();
                    else UpdateStudioContext();
                    InputHandled = true;
                    return;
                }
                if (WallEraseDrag && Tool == "free_erase")
                {
                    PointDesign(mp);
                    WallEraseDrag = false;
                    WallEraseStart = new Vector2Int(-1, -1);
                    WallEraseStartEdge = "";
                    Pinned = Candidate.Count > 0;
                    if (Pinned && PlacementReason() == "") ConfirmLayout();
                    else UpdateStudioContext();
                    InputHandled = true;
                    return;
                }
                if (FloorDrag && IsFloorTool())
                {
                    PointDesign(mp);
                    FloorDrag = false;
                    FloorStart = new Vector2Int(-1, -1);
                    Pinned = Candidate.Count > 0;
                    if (Pinned && PlacementReason() == "") ConfirmLayout();
                    else UpdateStudioContext();
                    InputHandled = true;
                    return;
                }
                if (BulldozeDrag && Tool == "bulldoze")
                {
                    var hp = PlaneHit(mp);
                    var bEnd = IsFinite(hp) ? ToUnityV2i(StudioLayout.Cell(ToSys(hp))) : BulldozeDragStart;
                    var moved = BulldozeDragMoved;
                    BulldozeDrag = false;
                    BulldozeDragMoved = false;
                    if (moved) BulldozeAddRect(BulldozeDragStart, bEnd);
                    else BulldozeToggleAt(mp);
                    BulldozeDragStart = new Vector2Int(-1, -1);
                    InputHandled = true;
                    return;
                }
            }

            if (ConfirmAction.StartsWith("hr_") || ConfirmAction == "cancel_job" || ConfirmAction == "overtime")
            {
                if (backKey)
                {
                    ConfirmAsk("");
                    InputHandled = true;
                }
                return;
            }

            if (Stage == "create")
            {
                if (backKey)
                {
                    Nav("title");
                    InputHandled = true;
                }
                return;
            }

            if (Stage == "play")
            {
                if (keyBlocking)
                {
                    if (Input.anyKeyDown) InputHandled = true;
                }
                else
                {
                    if (Input.GetKeyDown(KeyCode.F5))
                    {
                        NotifyOffice(ChapterSave.SaveFrom(Sim.State) ? Tx("Kaydedildi", "Saved") : Tx("Kayıt başarısız", "Save failed"));
                        Refresh();
                        InputHandled = true;
                        return;
                    }
                    if (Input.GetKeyDown(KeyCode.F9))
                    {
                        if (ValidSave()) ResumeSlot();
                        else { NotifyOffice(Tx("Kayıt bulunamadı", "No save found")); Refresh(); }
                        InputHandled = true;
                        return;
                    }
                    if (!Building && Sim.Phase <= 8)
                    {
                        if (Input.GetKeyDown(KeyCode.Space)) { SetSpeed(Sim.Office.GetInt("speed", 1) == 0 ? ResumeSpeed : 0); InputHandled = true; return; }
                        if (Input.GetKeyDown(KeyCode.Alpha1)) { SetSpeed(1); InputHandled = true; return; }
                        if (Input.GetKeyDown(KeyCode.Alpha2)) { SetSpeed(2); InputHandled = true; return; }
                        if (Input.GetKeyDown(KeyCode.Alpha3)) { SetSpeed(4); InputHandled = true; return; }
                        if (Input.GetKeyDown(KeyCode.Alpha4)) { SetSpeed(8); InputHandled = true; return; }
                    }
                    if (Input.GetKeyDown(KeyCode.B)) { ToggleBuild(); InputHandled = true; return; }
                    var ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                    if (Input.GetKeyDown(KeyCode.Z) && ctrl && !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift) && Building)
                    {
                        UndoBuild();
                        InputHandled = true;
                        return;
                    }
                    if (Input.GetKeyDown(KeyCode.R) && Building) { RotatePlacement(); InputHandled = true; return; }
                    if (Input.GetKeyDown(KeyCode.Delete) && Building && Tool == "bulldoze" && Candidate.Count > 0)
                    {
                        ConfirmLayout();
                        InputHandled = true;
                        return;
                    }
                    if (backKey && Building && Tool == "bulldoze" && Candidate.Count > 0)
                    {
                        ClearBulldozeSelection();
                        InputHandled = true;
                        return;
                    }
                    if (Input.GetKeyDown(KeyCode.V)) { ToggleStudioCam(); InputHandled = true; return; }
                    if (Input.GetKeyDown(KeyCode.H)) { ToggleHeatmap(); InputHandled = true; return; }
                    if (Input.GetKeyDown(KeyCode.T)) { CycleWalls(); InputHandled = true; return; }
                    if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && Building && Candidate.Count > 0)
                    {
                        ConfirmLayout();
                        InputHandled = true;
                        return;
                    }
                }

                // Check M / Esc from Menu071 before pointer/orbit handling
                base.OnInput();
                if (InputHandled) return;

                if (StudioSet == null || ConfirmAction != "") return;
                if (OfficeHudRef.NotificationsOpened)
                {
                    if (Input.GetMouseButtonDown(0))
                    {
                        OfficeHudRef.ToggleNotifications(this);
                        InputHandled = true;
                    }
                    return;
                }

                var orbitConsumed = !Walk && Orbit.Handle(IsoCamera, Data());
                if (orbitConsumed) InputHandled = true;

                var overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                var mousePos = (Vector2)Input.mousePosition;

                if (Building)
                {
                    if (!Walk && !orbitConsumed)
                    {
                        if (Input.GetMouseButtonUp(1) && !overUi)
                        {
                            if (StyleOpen) StyleOpen = false;
                            else if (Candidate.Count == 0 && FirstCorner.x == -1 && !AreaDrag) ClearDesign(true);
                            else ClearDesign();
                            Refresh();
                            InputHandled = true;
                            return;
                        }
                        HandleBuildPointer(overUi);
                    }
                }
                else if (!Walk && !overUi)
                {
                    if (!orbitConsumed && Input.GetMouseButtonUp(1))
                    {
                        var hit = PlaneHit(mousePos);
                        if (IsFinite(hit)) WalkToPoint(hit, true);
                        InputHandled = true;
                    }
                    else if (Input.GetMouseButtonDown(0))
                    {
                        ClickStudio(mousePos);
                        InputHandled = true;
                    }
                }
                else if (Walk && !overUi && Input.GetMouseButtonDown(0))
                {
                    ClickStudio(mousePos);
                    InputHandled = true;
                }
                return;
            }

            base.OnInput();
        }

        private void HandleBuildPointer(bool overUi)
        {
            var mousePos = (Vector2)Input.mousePosition;
            var movedPointer = !IsFinite(_lastPointerPos) || Vector2.Distance(mousePos, _lastPointerPos) > 0.25f;
            _lastPointerPos = mousePos;

            if (Tool == "select" && IsFinite(DragAnchor))
            {
                if (Input.GetMouseButton(0) && Vector2.Distance(mousePos, DragAnchor) > 8f)
                {
                    MoveItem();
                    MovingDrag = true;
                    PointDesign(mousePos);
                    InputHandled = true;
                    return;
                }
            }
            else if (Tool != "select" && movedPointer && !overUi)
            {
                PointDesign(mousePos);
            }

            if (Tool == "area" || Tool == "copy_bp")
            {
                if (Input.GetMouseButtonDown(0) && !overUi)
                {
                    var place = PlaneHit(mousePos);
                    if (!IsFinite(place)) return;
                    ClearDesign();
                    AreaStart = ToUnityV2i(StudioLayout.Cell(ToSys(place)));
                    AreaDrag = true;
                    InputHandled = true;
                }
                if (AreaDrag)
                {
                    PointDesign(mousePos);
                    if (Input.GetMouseButtonUp(0))
                    {
                        AreaDrag = false;
                        if (Tool == "copy_bp") FinishCopyBp();
                        else
                        {
                            Pinned = Candidate.Count > 0;
                            UpdateStudioContext();
                        }
                    }
                    InputHandled = true;
                }
                return;
            }

            if (IsRoomTool())
            {
                var p = PlaneHit(mousePos);
                if (Input.GetMouseButtonDown(0) && !overUi && IsFinite(p) && !RoomSecondCorner)
                {
                    ClearDesign();
                    if (!StudioLayout.WorkFloor(Data(), StudioLayout.Cell(ToSys(p))))
                    {
                        StudioNote = TextReason("bounds");
                        UpdateStudioContext();
                        InputHandled = true;
                        return;
                    }
                    StudioNote = "";
                    FirstCorner = ToUnityV2i(StudioLayout.Cell(ToSys(p)));
                    PointDesign(mousePos);
                    InputHandled = true;
                    return;
                }
                if (Input.GetMouseButton(0) && FirstCorner.x != -1)
                {
                    PointDesign(mousePos);
                }
                if (Input.GetMouseButtonUp(0) && FirstCorner.x != -1 && IsFinite(p))
                {
                    PointDesign(mousePos);
                    var c = ToUnityV2i(StudioLayout.Cell(ToSys(p)));
                    if (RoomSecondCorner || c != FirstCorner)
                    {
                        FirstCorner = new Vector2Int(-1, -1);
                        RoomSecondCorner = false;
                        Pinned = Candidate.Count > 0;
                    }
                    else
                    {
                        RoomSecondCorner = true;
                    }
                    UpdateStudioContext();
                    InputHandled = true;
                }
                return;
            }

            if (IsFloorTool())
            {
                var fp = PlaneHit(mousePos);
                if (Input.GetMouseButtonDown(0) && !overUi && IsFinite(fp))
                {
                    var fc = StudioLayout.Cell(ToSys(fp));
                    if (!StudioLayout.WorkFloor(Data(), fc))
                    {
                        StudioNote = TextReason("bounds");
                        UpdateStudioContext();
                        InputHandled = true;
                        return;
                    }
                    StudioNote = "";
                    FloorStart = ToUnityV2i(fc);
                    FloorDrag = true;
                    Pinned = false;
                    CursorCell = new Vector2Int(-9999, -9999);
                    PointDesign(mousePos);
                    InputHandled = true;
                    return;
                }
                if (FloorDrag)
                {
                    PointDesign(mousePos);
                    if (Input.GetMouseButtonUp(0))
                    {
                        FloorDrag = false;
                        FloorStart = new Vector2Int(-1, -1);
                        Pinned = Candidate.Count > 0;
                        if (Pinned && PlacementReason() == "") ConfirmLayout();
                        else UpdateStudioContext();
                    }
                    InputHandled = true;
                }
                return;
            }

            if (IsFreeWallTool())
            {
                var wp = Tool == "free_erase" ? AimPoint(mousePos) : PlaneHit(mousePos);
                var oList = StudioLayout.C.GetList("origin");
                var wOrigin = new SysVector2(Convert.ToSingle(oList[0]), Convert.ToSingle(oList[1]));
                var wCs = (float)StudioLayout.C.GetDouble("cell", 0.6);

                if (Tool == "box_room")
                {
                    if (Input.GetMouseButtonDown(0) && !overUi && IsFinite(wp))
                    {
                        var bc = StudioLayout.Cell(ToSys(wp));
                        if (!StudioLayout.WorkFloor(Data(), bc))
                        {
                            StudioNote = TextReason("bounds");
                            UpdateStudioContext();
                            InputHandled = true;
                            return;
                        }
                        StudioNote = "";
                        BoxRoomStart = ToUnityV2i(bc);
                        BoxRoomDrag = true;
                        BoxRoomDims = Vector2Int.zero;
                        Pinned = false;
                        Candidate.Clear();
                        PointDesign(mousePos);
                        InputHandled = true;
                        return;
                    }
                    if (BoxRoomDrag)
                    {
                        PointDesign(mousePos);
                        if (Input.GetMouseButtonUp(0))
                        {
                            BoxRoomDrag = false;
                            BoxRoomStart = new Vector2Int(-1, -1);
                            Pinned = Candidate.Count > 0;
                            if (Pinned && PlacementReason() == "") ConfirmLayout();
                            else UpdateStudioContext();
                        }
                        InputHandled = true;
                    }
                    return;
                }

                if (Tool == "free_wall")
                {
                    if (Input.GetMouseButtonDown(0) && !overUi && IsFinite(wp))
                    {
                        var edge = FreeformWalls.NearestEdgeStable(ToSys(wp), wOrigin, wCs, LastHoverEdge);
                        if (!string.IsNullOrEmpty(edge))
                        {
                            LastHoverEdge = edge;
                            WallDrag = true;
                            WallDragStartWorld = wp;
                            WallDragStartEdge = edge;
                            Pinned = false;
                            Candidate.Clear();
                            PointDesign(mousePos);
                        }
                        InputHandled = true;
                        return;
                    }
                    if (WallDrag)
                    {
                        PointDesign(mousePos);
                        if (Input.GetMouseButtonUp(0))
                        {
                            WallDrag = false;
                            WallDragStartWorld = InfVec();
                            WallDragStartEdge = "";
                            Pinned = Candidate.Count > 0;
                            if (Pinned && PlacementReason() == "") ConfirmLayout();
                            else UpdateStudioContext();
                        }
                        InputHandled = true;
                    }
                    return;
                }

                if (Tool == "free_erase")
                {
                    if (Input.GetMouseButtonDown(0) && !overUi && IsFinite(wp))
                    {
                        var edge = FreeformWalls.NearestEdgeStable(ToSys(wp), wOrigin, wCs, LastHoverEdge);
                        LastHoverEdge = edge;
                        WallEraseDrag = true;
                        WallEraseStart = ToUnityV2i(StudioLayout.Cell(ToSys(wp)));
                        WallEraseStartEdge = edge;
                        Pinned = false;
                        Candidate.Clear();
                        PointDesign(mousePos);
                        InputHandled = true;
                        return;
                    }
                    if (WallEraseDrag)
                    {
                        PointDesign(mousePos);
                        if (Input.GetMouseButtonUp(0))
                        {
                            WallEraseDrag = false;
                            WallEraseStart = new Vector2Int(-1, -1);
                            WallEraseStartEdge = "";
                            Pinned = Candidate.Count > 0;
                            if (Pinned && PlacementReason() == "") ConfirmLayout();
                            else UpdateStudioContext();
                        }
                        InputHandled = true;
                    }
                    return;
                }

                if (Input.GetMouseButtonDown(0) && !overUi)
                {
                    Pinned = false;
                    PointDesign(mousePos);
                    Pinned = Candidate.Count > 0;
                    if (Pinned && PlacementReason() == "") ConfirmLayout();
                    else UpdateStudioContext();
                    InputHandled = true;
                }
                return;
            }

            if (Tool == "bulldoze")
            {
                var bWp = PlaneHit(mousePos);
                if (Input.GetMouseButtonDown(0) && !overUi && IsFinite(bWp))
                {
                    BulldozeDrag = true;
                    BulldozeDragStart = ToUnityV2i(StudioLayout.Cell(ToSys(bWp)));
                    BulldozeDragMoved = false;
                    InputHandled = true;
                    return;
                }
                if (BulldozeDrag)
                {
                    PointDesign(mousePos);
                    if (Input.GetMouseButtonUp(0))
                    {
                        var bEnd = IsFinite(bWp) ? ToUnityV2i(StudioLayout.Cell(ToSys(bWp))) : BulldozeDragStart;
                        var moved = BulldozeDragMoved;
                        BulldozeDrag = false;
                        BulldozeDragMoved = false;
                        if (moved) BulldozeAddRect(BulldozeDragStart, bEnd);
                        else BulldozeToggleAt(mousePos);
                        BulldozeDragStart = new Vector2Int(-1, -1);
                    }
                    InputHandled = true;
                }
                return;
            }

            if (Tool == "select")
            {
                if (Input.GetMouseButtonDown(0) && !overUi)
                {
                    ClickStudio(mousePos);
                    DragAnchor = !string.IsNullOrEmpty(SelectedItem) ? mousePos : InfVec2();
                    InputHandled = true;
                }
                else if (Input.GetMouseButtonUp(0))
                {
                    DragAnchor = InfVec2();
                }
                return;
            }

            if (Input.GetMouseButtonUp(0) && MovingDrag)
            {
                MovingDrag = false;
                PointDesign(mousePos);
                Pinned = Candidate.Count > 0;
                UpdateStudioContext();
                InputHandled = true;
                return;
            }

            if (Input.GetMouseButtonDown(0) && !overUi)
            {
                Pinned = false;
                PointDesign(mousePos);
                Pinned = Candidate.Count > 0;
                UpdateStudioContext();
                InputHandled = true;
            }
        }

        public void PointDesign(Vector2 screen)
        {
            if (Pinned || StudioSet == null) return;
            var d = Data();
            var p = AimPoint(screen);

            if (Tool == "copy_bp")
            {
                if (!AreaDrag || !IsFinite(p)) return;
                var endCell = ToUnityV2i(StudioLayout.Cell(ToSys(p)));
                if (Candidate.Count > 0 && endCell == CursorCell) return;
                CursorCell = endCell;
                Candidate = new Dictionary<string, object>
                {
                    ["op"] = "copy_bp",
                    ["from"] = new List<object> { AreaStart.x, AreaStart.y },
                    ["to"] = new List<object> { CursorCell.x, CursorCell.y },
                };
                StudioSet.PreviewArea(d, Candidate, new Dictionary<string, object>());
                UpdateStudioContext();
                return;
            }

            if (Tool == "place_bp")
            {
                if (BlueprintClip.Count == 0 || !IsFinite(p))
                {
                    Candidate.Clear();
                    AreaReport.Clear();
                    StudioSet.PreviewArea(d, new Dictionary<string, object>(), AreaReport);
                    UpdateStudioContext(BlueprintClip.Count == 0 ? "template_missing" : "bounds");
                    return;
                }
                var bc = ToUnityV2i(StudioLayout.Cell(ToSys(p)));
                if (Candidate.Count > 0 && bc == CursorCell) return;
                CursorCell = bc;
                Candidate = new Dictionary<string, object>
                {
                    ["op"] = "place_blueprint",
                    ["at"] = new List<object> { bc.x, bc.y },
                    ["rot"] = RotationSlot,
                    ["blueprint"] = BlueprintClip,
                };
                RefreshArea();
                return;
            }

            if (Tool == "area")
            {
                if (!AreaDrag || !IsFinite(p)) return;
                var endCell = ToUnityV2i(StudioLayout.Cell(ToSys(p)));
                if (Candidate.Count > 0 && endCell == CursorCell) return;
                CursorCell = endCell;
                Candidate = new Dictionary<string, object>
                {
                    ["op"] = "template_batch",
                    ["unified"] = true,
                    ["from"] = new List<object> { AreaStart.x, AreaStart.y },
                    ["to"] = new List<object> { CursorCell.x, CursorCell.y },
                    ["rot"] = RotationSlot,
                };
                if (string.IsNullOrEmpty(AreaName))
                {
                    Candidate["spec"] = new Dictionary<string, object>
                    {
                        ["tier"] = Station.Desk,
                        ["pc_tier"] = Station.Pc,
                        ["parts"] = new Dictionary<string, object>(Station.Parts),
                    };
                }
                else
                {
                    Candidate["name"] = AreaName;
                }
                RefreshArea();
                return;
            }

            var items = d.GetDict("items");
            var stock = Tool == "depot" ? d.GetDict("depot").GetDict(DepotId) : new Dictionary<string, object>();
            if (Tool == "bulldoze")
            {
                if (BulldozeDrag && IsFinite(p))
                {
                    var curBd = ToUnityV2i(StudioLayout.Cell(ToSys(p)));
                    if (curBd != BulldozeDragStart) BulldozeDragMoved = true;
                    if (BulldozeDragMoved)
                    {
                        var previewBd = BulldozeCollectRect(BulldozeDragStart, curBd);
                        StudioSet.Preview(d, previewBd, true, true);
                    }
                }
                return;
            }

            var stockKind = stock.GetString("kind", "");
            var selectedKind = items.GetDict(SelectedItem).GetString("kind", "");
            var mounted = (DepotUpgrade && stockKind == "desk")
                || StudioLayout.MountedKind(stockKind)
                || StudioLayout.MountedKind(Tool)
                || (Tool == "move" && items.ContainsKey(SelectedItem) && StudioLayout.MountedKind(selectedKind));
            if (mounted)
            {
                var cam = ActivePlayCamera();
                if (cam != null)
                {
                    var hit = StudioSet.Pick(cam.ScreenPointToRay(screen));
                    var hitItem = items.GetDict(hit);
                    if (hitItem.GetString("kind", "") == "desk")
                        p = StudioSet.Center(hitItem);
                    else if (StudioLayout.MountedKind(hitItem.GetString("kind", "")))
                        p = StudioSet.Center(items.GetDict(hitItem.GetString("desk", "")));
                }
            }

            if (IsFloorTool())
            {
                if (!IsFinite(p))
                {
                    Candidate.Clear();
                    StudioSet.Preview(d, Candidate, false, true);
                    UpdateStudioContext();
                    return;
                }
                var fc = StudioLayout.Cell(ToSys(p));
                if (!StudioLayout.WorkFloor(d, fc))
                {
                    Candidate.Clear();
                    StudioSet.Preview(d, Candidate, false, true);
                    UpdateStudioContext("bounds");
                    return;
                }
                var fcU = ToUnityV2i(fc);
                if (fcU == CursorCell && Candidate.Count > 0) return;
                CursorCell = fcU;
                var fstart = (FloorDrag && FloorStart.x != -1) ? ToCoreInt2(FloorStart) : new CoreInt2(fc.X, fc.Y);
                var fcellsV = FloorTiles.RectCells(fstart, new CoreInt2(fc.X, fc.Y));
                var fcells = new List<object>(fcellsV.Count);
                var allOk = true;
                foreach (var cc in fcellsV)
                {
                    if (!StudioLayout.WorkFloor(d, new CoreV2Int(cc.X, cc.Y))) allOk = false;
                    fcells.Add(new List<object> { cc.X, cc.Y });
                }
                Candidate = Tool == "floor_paint"
                    ? new Dictionary<string, object> { ["op"] = "set_floors", ["floor"] = FloorType, ["cells"] = fcells }
                    : new Dictionary<string, object> { ["op"] = "remove_floors", ["cells"] = fcells };
                var flWhy = allOk ? PlacementReason() : "bounds";
                StudioSet.Preview(d, Candidate, flWhy == "", true);
                UpdateStudioContext(flWhy);
                return;
            }

            if (IsFreeWallTool())
            {
                if (!IsFinite(p))
                {
                    Candidate.Clear();
                    StudioSet.Preview(d, Candidate, false, true);
                    UpdateStudioContext();
                    return;
                }
                var oList = StudioLayout.C.GetList("origin");
                var wOrigin = new SysVector2(Convert.ToSingle(oList[0]), Convert.ToSingle(oList[1]));
                var wCs = (float)StudioLayout.C.GetDouble("cell", 0.6);

                if (Tool == "box_room")
                {
                    if (!BoxRoomDrag || BoxRoomStart.x == -1)
                    {
                        Candidate.Clear();
                        BoxRoomDims = Vector2Int.zero;
                        StudioSet.Preview(d, Candidate, false, true);
                        UpdateStudioContext();
                        return;
                    }
                    var bcCur = StudioLayout.Cell(ToSys(p));
                    if (!StudioLayout.WorkFloor(d, bcCur))
                    {
                        Candidate.Clear();
                        BoxRoomDims = Vector2Int.zero;
                        StudioSet.Preview(d, Candidate, false, true);
                        UpdateStudioContext("bounds");
                        return;
                    }
                    var edgesBox = FreeformWalls.BoxEdges(ToCoreInt2(BoxRoomStart), new CoreInt2(bcCur.X, bcCur.Y));
                    var wspecBox = FreeformWalls.WallSpec(FreeWallType);
                    var rawEdges = new List<object>(edgesBox.Count);
                    foreach (var ek in edgesBox) rawEdges.Add(ek);
                    var nextBox = new Dictionary<string, object>
                    {
                        ["op"] = "add_walls",
                        ["edges"] = rawEdges,
                        ["kind"] = wspecBox.GetString("kind", "office"),
                        ["type"] = FreeWallType,
                    };
                    var bwBox = Mathf.Max(BoxRoomStart.x, bcCur.X) - Mathf.Min(BoxRoomStart.x, bcCur.X) + 1;
                    var bhBox = Mathf.Max(BoxRoomStart.y, bcCur.Y) - Mathf.Min(BoxRoomStart.y, bcCur.Y) + 1;
                    var nextDims = new Vector2Int(bwBox, bhBox);
                    if (JsonHelper.Stringify(Candidate) == JsonHelper.Stringify(nextBox) && BoxRoomDims == nextDims) return;
                    BoxRoomDims = nextDims;
                    Candidate = nextBox;
                    var boxWhy = PlacementReason();
                    StudioSet.Preview(d, Candidate, boxWhy == "", true);
                    UpdateStudioContext(boxWhy);
                    return;
                }

                if (Tool == "free_wall" && WallDrag && IsFinite(WallDragStartWorld))
                {
                    var dragEdges = FreeformWalls.DragLineEdges(ToSys(WallDragStartWorld), ToSys(p), wOrigin, wCs, WallDragStartEdge);
                    if (dragEdges.Count == 0) return;
                    var wspecD = FreeformWalls.WallSpec(FreeWallType);
                    var wkindD = wspecD.GetString("kind", "office");
                    Dictionary<string, object> nextCand;
                    if (dragEdges.Count == 1)
                    {
                        nextCand = new Dictionary<string, object>
                        {
                            ["op"] = "add_wall",
                            ["edge"] = dragEdges[0],
                            ["kind"] = wkindD,
                            ["type"] = FreeWallType,
                        };
                    }
                    else
                    {
                        var list = new List<object>(dragEdges.Count);
                        foreach (var de in dragEdges) list.Add(de);
                        nextCand = new Dictionary<string, object>
                        {
                            ["op"] = "add_walls",
                            ["edges"] = list,
                            ["kind"] = wkindD,
                            ["type"] = FreeWallType,
                        };
                    }
                    if (JsonHelper.Stringify(Candidate) == JsonHelper.Stringify(nextCand)) return;
                    Candidate = nextCand;
                    var wallDragWhy = PlacementReason();
                    StudioSet.Preview(d, Candidate, wallDragWhy == "", true);
                    UpdateStudioContext(wallDragWhy);
                    return;
                }

                if (Tool == "free_erase" && WallEraseDrag && WallEraseStart.x != -1)
                {
                    var curCell = ToUnityV2i(StudioLayout.Cell(ToSys(p)));
                    Dictionary<string, object> nextErase;
                    if (curCell == WallEraseStart)
                    {
                        var eEdge = !string.IsNullOrEmpty(WallEraseStartEdge)
                            ? WallEraseStartEdge
                            : FreeformWalls.NearestEdgeStable(ToSys(p), wOrigin, wCs, LastHoverEdge);
                        nextErase = new Dictionary<string, object> { ["op"] = "remove_wall", ["edge"] = eEdge };
                    }
                    else
                    {
                        var selEdges = FreeformWalls.WallsInRect(d, ToCoreInt2(WallEraseStart), ToCoreInt2(curCell));
                        if (selEdges.Count == 0)
                        {
                            Candidate.Clear();
                            StudioSet.Preview(d, Candidate, false, true);
                            UpdateStudioContext("unknown");
                            return;
                        }
                        var list = new List<object>(selEdges.Count);
                        foreach (var se in selEdges) list.Add(se);
                        nextErase = new Dictionary<string, object> { ["op"] = "remove_walls", ["edges"] = list };
                    }
                    if (JsonHelper.Stringify(Candidate) == JsonHelper.Stringify(nextErase)) return;
                    Candidate = nextErase;
                    var eraseWhy = PlacementReason();
                    StudioSet.Preview(d, Candidate, eraseWhy == "", true);
                    UpdateStudioContext(eraseWhy);
                    return;
                }

                var edge = FreeformWalls.NearestEdgeStable(ToSys(p), wOrigin, wCs, LastHoverEdge);
                if (string.IsNullOrEmpty(edge)) return;
                LastHoverEdge = edge;
                if (Candidate.Count > 0 && Candidate.GetString("edge", "") == edge) return;

                if (Tool == "free_wall")
                {
                    var wspec = FreeformWalls.WallSpec(FreeWallType);
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "add_wall",
                        ["edge"] = edge,
                        ["kind"] = wspec.GetString("kind", "office"),
                        ["type"] = FreeWallType,
                    };
                }
                else if (Tool == "free_door")
                {
                    var wDict = d.GetDict("walls").GetDict(edge);
                    var hasDoor = wDict.GetBool("door", false);
                    var curDt = wDict.GetString("door_type", "");
                    var wantDoor = !hasDoor || curDt != FreeDoorType;
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "set_wall_door",
                        ["edge"] = edge,
                        ["door"] = wantDoor,
                    };
                    if (wantDoor) Candidate["door_type"] = FreeDoorType;
                }
                else if (Tool == "free_window")
                {
                    var hasWin = d.GetDict("walls").GetDict(edge).GetBool("window", false);
                    Candidate = WindowOrder(d, edge, !hasWin);
                }
                else
                {
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "remove_wall",
                        ["edge"] = edge,
                    };
                }
                var wallWhy = PlacementReason();
                StudioSet.Preview(d, Candidate, wallWhy == "", true);
                UpdateStudioContext(wallWhy);
                return;
            }

            if (!IsFinite(p) || (!IsRoomTool() && !StudioLayout.WorkFloor(d, StudioLayout.Cell(ToSys(p)))))
            {
                Candidate.Clear();
                StudioSet.Preview(d, Candidate, false, true);
                UpdateStudioContext();
                return;
            }

            var c = ToUnityV2i(StudioLayout.Cell(ToSys(p)));
            if (c == CursorCell && Candidate.Count > 0 && (!Candidate.ContainsKey("rot") || mounted || Candidate.GetInt("rot", 0) == RotationSlot)) return;
            CursorCell = c;

            if (IsRoomTool())
            {
                if (FirstCorner.x == -1) return;
                var lowX = Mathf.Min(c.x, FirstCorner.x);
                var lowY = Mathf.Min(c.y, FirstCorner.y);
                var hiX = Mathf.Max(c.x, FirstCorner.x) + 1;
                var hiY = Mathf.Max(c.y, FirstCorner.y) + 1;
                var box = new List<object> { lowX, lowY, hiX - lowX, hiY - lowY };
                var r = new CoreRect2i(lowX, lowY, hiX - lowX, hiY - lowY);
                if (Tool == "resize_room" && !string.IsNullOrEmpty(SelectedRoom))
                {
                    var bnd = StudioLayout.Bounds();
                    if (SelectedRoom == "legacy" && bnd.Contains(new CoreV2Int(r.Position.X, r.Position.Y)) && bnd.Contains(new CoreV2Int(r.End.X - 1, r.End.Y - 1)))
                        Candidate = new Dictionary<string, object> { ["op"] = "room", ["rect"] = box };
                    else
                        Candidate = new Dictionary<string, object> { ["op"] = "resize_room", ["id"] = SelectedRoom, ["rect"] = box };
                    var prevSide = StudioLayout.RoomDoorSide(StudioLayout.RoomById(d, SelectedRoom));
                    if (RoomDoorSide != prevSide || RoomDoorSide != "north")
                        Candidate["door_side"] = RoomDoorSide;
                }
                else if (Tool == "office_room")
                {
                    Candidate = new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "office", ["rect"] = box };
                    if (RoomDoorSide != "north") Candidate["door_side"] = RoomDoorSide;
                }
                else
                {
                    var legRoom = d.GetList("room");
                    var roomsD = d.GetDict("rooms");
                    var bnd = StudioLayout.Bounds();
                    var inBnd = bnd.Contains(new CoreV2Int(r.Position.X, r.Position.Y)) && bnd.Contains(new CoreV2Int(r.End.X - 1, r.End.Y - 1));
                    var useLegacy = inBnd && ((legRoom.Count == 0 && roomsD.Count == 0) || (legRoom.Count > 0 && r.Intersects(new CoreRect2i(StudioLayout.Rect(legRoom).Position.X, StudioLayout.Rect(legRoom).Position.Y, StudioLayout.Rect(legRoom).Size.X, StudioLayout.Rect(legRoom).Size.Y))));
                    Candidate = useLegacy
                        ? new Dictionary<string, object> { ["op"] = "room", ["rect"] = box }
                        : new Dictionary<string, object> { ["op"] = "add_room", ["kind"] = "server", ["rect"] = box };
                    if (RoomDoorSide != "north") Candidate["door_side"] = RoomDoorSide;
                }
            }
            else
            {
                var id = "";
                var cCore = ToCoreV2i(c);
                foreach (var kv in items)
                {
                    if (kv.Value is not Dictionary<string, object> e) continue;
                    if (e.GetString("kind", "") == "desk" && StudioLayout.Footprint(e).Contains(cCore))
                    {
                        id = kv.Key;
                        break;
                    }
                }
                if (Tool == "move" && items.ContainsKey(SelectedItem))
                {
                    if (!StudioLayout.MountedKind(selectedKind)) id = "";
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "move",
                        ["id"] = SelectedItem,
                        ["pos"] = new List<object> { c.x, c.y },
                        ["rot"] = RotationSlot,
                        ["desk"] = id,
                    };
                }
                else if (Tool == "depot" && stock.Count > 0)
                {
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = DepotUpgrade ? "upgrade" : "install",
                        ["id"] = DepotId,
                    };
                    if (mounted) Candidate["desk"] = id;
                    else
                    {
                        Candidate["pos"] = new List<object> { c.x, c.y };
                        Candidate["rot"] = RotationSlot;
                    }
                }
                else if (Tool == "station")
                {
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "put",
                        ["kind"] = "desk",
                        ["tier"] = Station.Desk,
                        ["pc_tier"] = Station.Pc,
                        ["pos"] = new List<object> { c.x, c.y },
                        ["rot"] = RotationSlot,
                    };
                    if (Station.Parts.Count > 0) Candidate["parts"] = new Dictionary<string, object>(Station.Parts);
                }
                else if (StudioLayout.C.GetDict("assets").ContainsKey(Tool))
                {
                    Candidate = new Dictionary<string, object>
                    {
                        ["op"] = "put",
                        ["kind"] = Tool,
                        ["pos"] = new List<object> { c.x, c.y },
                        ["rot"] = RotationSlot,
                        ["desk"] = id,
                    };
                    if (Tool == "desk" || Tool == "pc" || Tool == "monitor" || ((Tool == "rack" || Tool == "ac" || HasDesigns(Tool)) && Tier > 0))
                        Candidate["tier"] = Tier;
                }

                if (!string.IsNullOrEmpty(id) && (StudioLayout.MountedKind(Tool) || (Tool == "move" && StudioLayout.MountedKind(selectedKind))))
                {
                    var deskIt = items.GetDict(id);
                    Candidate["pos"] = new List<object>(deskIt.GetList("pos"));
                    Candidate["rot"] = deskIt.GetInt("rot", 0);
                }
            }

            var reason = PlacementReason();
            StudioSet.Preview(d, Candidate, reason == "", true);
            UpdateStudioContext(reason);
        }

        public void ToggleStudioCam()
        {
            OfficeHudRef.NotificationsOpened = false;
            Quick.Clear();
            StopDesk();
            ClearDesign(true);
            Walk = !Walk;
            if (Person != null) Person.SetActive(!Walk);
            if (Walk && PovCamera != null)
            {
                var floorPos = Person != null ? Person.transform.position : Vector3.zero;
                Orbit.EnterPov(PovCamera, floorPos, 0f, OfficeCamera.PovDefaultPitch);
                CursorYaw = 0f;
                ViewPitch = OfficeCamera.PovDefaultPitch;
                SetActiveCamera(PovCamera);
            }
            else if (Person != null && PovCamera != null)
            {
                Person.transform.position = Orbit.ExitPov(PovCamera);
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
            OfficeStyle.Apply(gameObject, Sim.OfficeStyle, StudioSet, Courtyard, SunLight);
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
                var inParts = BuildCategory == 1 && (k == "desk" || k == "pc" || k == "monitor");
                for (var i = 0; i < BuildGroups.Length; i++)
                {
                    if (!inParts && Array.IndexOf(BuildGroups[i], k) >= 0) { BuildCategory = i; break; }
                }
                if (k == "area" || k == "desk" || k == "pc" || k == "monitor") BuildCategory = 1;
                if (k == "depot" || k == "move") BuildCategory = 3;
            }
            Tier = 0;
            StudioNote = "";
            Tool = k;
            ClearDesign();
            Refresh();
        }

        private Camera ActivePlayCamera()
        {
            if (Walk && PovCamera != null && PovCamera.enabled) return PovCamera;
            if (IsoCamera != null && IsoCamera.enabled) return IsoCamera;
            return Camera.main ?? IsoCamera ?? PovCamera;
        }

        public Vector3 PlaneHit(Vector2 screen)
        {
            var cam = ActivePlayCamera();
            if (cam == null) return InfVec();
            var ray = cam.ScreenPointToRay(screen);
            if (Mathf.Abs(ray.direction.y) < 0.0001f) return InfVec();
            var t = -ray.origin.y / ray.direction.y;
            return t >= 0f ? ray.origin + ray.direction * t : InfVec();
        }

        /// <summary>Floor point meant by the pointer. Tools that work on walls take the wall under the pointer, not the floor hidden behind it.</summary>
        public Vector3 AimPoint(Vector2 screen)
        {
            var onWall = Tool == "free_door" || Tool == "free_window" || Tool == "free_erase" || Tool == "bulldoze";
            var hangs = HangsOnWall();
            var cam = ActivePlayCamera();
            if ((!onWall && !hangs) || cam == null || StudioSet == null
                || !StudioSet.PickWall(cam.ScreenPointToRay(screen), out var at, out var facing)) return PlaneHit(screen);
            if (!hangs) return at;
            // Rotation whose back is this wall: 0 = -z, 1 = -x, 2 = +z, 3 = +x.
            RotationSlot = facing.z > 0.5f ? 0 : facing.x > 0.5f ? 1 : facing.z < -0.5f ? 2 : 3;
            return at + facing * 0.3f;
        }

        private bool HangsOnWall()
        {
            var d = Data();
            if (Tool == "depot") return StudioLayout.WallHung(d.GetDict("depot").GetDict(DepotId));
            if (Tool == "move") return StudioLayout.WallHung(d.GetDict("items").GetDict(SelectedItem));
            return StudioLayout.WallHung(new Dictionary<string, object> { ["kind"] = Tool, ["tier"] = Tier });
        }

        /// <summary>Opens or closes a run of wall pieces around the aimed one, shifted along the wall when a corner or a door is in the way.</summary>
        private Dictionary<string, object> WindowOrder(Dictionary<string, object> d, string edge, bool open)
        {
            var order = new Dictionary<string, object> { ["op"] = "set_wall_window", ["edge"] = edge, ["window"] = open };
            var pts = FreeformWalls.EdgeEndpoints(edge);
            var walls = d.GetDict("walls");
            if (WindowSpan < 2 || pts.Count != 2 || !walls.ContainsKey(edge)) return order;
            var step = pts[1] - pts[0];

            List<string> Run(CoreInt2 from, CoreInt2 dir)
            {
                var found = new List<string>();
                for (var i = 0; i < WindowSpan - 1; i++)
                {
                    var key = FreeformWalls.EdgeFromPoints(from, from + dir);
                    if (!walls.TryGetValue(key, out var raw) || raw is not Dictionary<string, object> wall
                        || wall.GetBool("door", false) || (!open && !wall.GetBool("window", false))) break;
                    found.Add(key);
                    from += dir;
                }
                return found;
            }

            var before = Run(pts[0], new CoreInt2(0, 0) - step);
            var after = Run(pts[1], step);
            var left = Mathf.Min(before.Count, (WindowSpan - 1) / 2);
            var right = Mathf.Min(after.Count, WindowSpan - 1 - left);
            left = Mathf.Min(before.Count, WindowSpan - 1 - right);
            var edges = new List<object>();
            for (var i = left - 1; i >= 0; i--) edges.Add(before[i]);
            edges.Add(edge);
            for (var i = 0; i < right; i++) edges.Add(after[i]);
            if (edges.Count > 1) order["edges"] = edges;
            return order;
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

        private string DoorSideLabel(string side) => side switch
        {
            "east" => Tx("Doğu", "East"),
            "south" => Tx("Güney", "South"),
            "west" => Tx("Batı", "West"),
            _ => Tx("Kuzey", "North"),
        };

        public void RotateSelectedRoomDoor()
        {
            var d = Data();
            var rm = StudioLayout.RoomById(d, SelectedRoom);
            if (rm.Count == 0) return;
            var sides = StudioLayout.DOOR_SIDES;
            var cur = StudioLayout.RoomDoorSide(rm);
            var curIdx = Mathf.Max(0, sides.IndexOf(cur));
            var lastWhy = "";
            for (var step = 1; step < sides.Count; step++)
            {
                var nextSide = sides[(curIdx + step) % sides.Count];
                var order = new Dictionary<string, object> { ["op"] = "rotate_room_door", ["id"] = SelectedRoom, ["door_side"] = nextSide };
                var why = Sim.StudioReason(order);
                if (why == "")
                {
                    if (Sim.StudioAction(order))
                    {
                        RoomDoorSide = nextSide;
                        OfficeAudioRef?.Cue("rotate");
                        StudioNote = string.Format(Tx("Kapı yönü: {0}", "Door side: {0}"), DoorSideLabel(nextSide));
                        Refresh();
                        return;
                    }
                }
                lastWhy = why;
            }
            StudioNote = Tx("Kapı çevrilemedi", "Cannot rotate door") + (lastWhy != "" ? " · " + TextReason(lastWhy) : "");
            NotifyOffice(StudioNote);
            Refresh();
        }

        public void RotatePlacement()
        {
            var d = Data();
            if (Tool == "floor_paint")
            {
                var ftypes = FloorTiles.Ids();
                if (ftypes.Count > 0)
                {
                    var fidx = ftypes.IndexOf(FloorType);
                    FloorType = ftypes[(fidx + 1) % ftypes.Count];
                }
                OfficeAudioRef?.Cue("rotate");
                if (Candidate.Count > 0 && Candidate.GetString("op", "") == "set_floors")
                {
                    Candidate["floor"] = FloorType;
                    var flWhy = PlacementReason();
                    StudioSet?.Preview(d, Candidate, flWhy == "", true);
                    UpdateStudioContext(flWhy);
                }
                else
                {
                    UpdateStudioContext();
                }
                return;
            }
            if (Tool == "free_window")
            {
                WindowSpan = WindowSpans[(Array.IndexOf(WindowSpans, WindowSpan) + 1) % WindowSpans.Length];
                OfficeAudioRef?.Cue("rotate");
                ClearDesign();
                Refresh();
                return;
            }
            if (Tool == "free_door")
            {
                var dtypes = FreeformWalls.DoorTypes;
                var didx = dtypes.IndexOf(FreeDoorType);
                FreeDoorType = dtypes[(didx + 1) % dtypes.Count];
                OfficeAudioRef?.Cue("rotate");
                if (Candidate.Count > 0 && Candidate.GetString("op", "") == "set_wall_door")
                {
                    var dEdge = Candidate.GetString("edge", "");
                    var wDict = d.GetDict("walls").GetDict(dEdge);
                    var hasD = wDict.GetBool("door", false);
                    var curD = wDict.GetString("door_type", "");
                    var wantD = !hasD || curD != FreeDoorType;
                    Candidate["door"] = wantD;
                    if (wantD) Candidate["door_type"] = FreeDoorType;
                    else Candidate.Remove("door_type");
                    var fdWhy = PlacementReason();
                    StudioSet?.Preview(d, Candidate, fdWhy == "", true);
                    UpdateStudioContext(fdWhy);
                }
                else
                {
                    UpdateStudioContext();
                }
                return;
            }
            if (Tool == "free_wall" || Tool == "box_room")
            {
                var wtypes = FreeformWalls.WallTypes;
                var widx = wtypes.IndexOf(FreeWallType);
                FreeWallType = wtypes[(widx + 1) % wtypes.Count];
                FreeWallKind = FreeformWalls.WallSpec(FreeWallType).GetString("kind", "office");
                OfficeAudioRef?.Cue("rotate");
                var cop = Candidate.GetString("op", "");
                if (Candidate.Count > 0 && (cop == "add_wall" || cop == "add_walls"))
                {
                    Candidate["type"] = FreeWallType;
                    Candidate["kind"] = FreeWallKind;
                    var fwWhy = PlacementReason();
                    StudioSet?.Preview(d, Candidate, fwWhy == "", true);
                    UpdateStudioContext(fwWhy);
                }
                else
                {
                    UpdateStudioContext();
                }
                return;
            }
            if (IsRoomTool())
            {
                var sides = StudioLayout.DOOR_SIDES;
                var idx = Mathf.Max(0, sides.IndexOf(RoomDoorSide));
                RoomDoorSide = sides[(idx + 1) % sides.Count];
                OfficeAudioRef?.Cue("rotate");
                var cop = Candidate.GetString("op", "");
                if (Candidate.Count > 0 && (cop == "room" || cop == "add_room" || cop == "resize_room"))
                {
                    var keepSide = RoomDoorSide != "north";
                    if (cop == "resize_room")
                        keepSide = keepSide || StudioLayout.RoomDoorSide(StudioLayout.RoomById(d, Candidate.GetString("id", ""))) != "north";
                    else if (cop == "room")
                        keepSide = keepSide || d.GetString("room_door_side", "north") != "north";
                    if (keepSide) Candidate["door_side"] = RoomDoorSide;
                    else Candidate.Remove("door_side");
                    var rmWhy = PlacementReason();
                    StudioSet?.Preview(d, Candidate, rmWhy == "", true);
                    UpdateStudioContext(rmWhy);
                }
                else
                {
                    UpdateStudioContext();
                }
                return;
            }
            if (Tool == "select" && !string.IsNullOrEmpty(SelectedRoom) && StudioLayout.RoomById(d, SelectedRoom).Count > 0)
            {
                RotateSelectedRoomDoor();
                return;
            }

            var items = d.GetDict("items");
            var kind = ((Tool == "select" || Tool == "move") && items.ContainsKey(SelectedItem))
                ? items.GetDict(SelectedItem).GetString("kind", "")
                : Tool;
            if (Tool == "depot") kind = d.GetDict("depot").GetDict(DepotId).GetString("kind", "");
            if (StudioLayout.MountedKind(kind))
            {
                StudioNote = Tx("Bağlı parçayı döndürmek için masayı döndür.", "Rotate the desk to turn its attached parts.");
                UpdateStudioContext();
                return;
            }
            var level = Tier;
            if ((Tool == "select" || Tool == "move") && items.ContainsKey(SelectedItem)) level = items.GetDict(SelectedItem).GetInt("tier", 0);
            if (Tool == "depot") level = d.GetDict("depot").GetDict(DepotId).GetInt("tier", 0);
            if ((Tool == "select" || Tool == "move") && Candidate.Count == 0 && items.ContainsKey(SelectedItem))
            {
                var item = items.GetDict(SelectedItem);
                Tool = "move";
                RotationSlot = item.GetInt("rot", 0);
                Pinned = true;
                Candidate = new Dictionary<string, object>
                {
                    ["op"] = "move",
                    ["id"] = SelectedItem,
                    ["pos"] = new List<object>(item.GetList("pos")),
                    ["rot"] = RotationSlot,
                    ["desk"] = item.GetString("desk", ""),
                };
            }
            RotationSlot = (RotationSlot + 1) % 4;
            if (Candidate.ContainsKey("rot") || (Tool != "room" && Tool != "office_room" && Tool != "resize_room" && Tool != "select" && Tool != "parts"))
                OfficeAudioRef?.Cue("rotate");
            if (Candidate.ContainsKey("rot"))
            {
                Candidate["rot"] = RotationSlot;
                var op = Candidate.GetString("op", "");
                if (op == "template_batch" || op == "place_blueprint")
                {
                    RefreshArea();
                    return;
                }
                var why = PlacementReason();
                StudioSet?.Preview(d, Candidate, why == "", true);
                UpdateStudioContext(why);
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

            if (op == "add_wall" || op == "add_walls")
            {
                var checkEdges = op == "add_wall"
                    ? new List<object> { Candidate.GetString("edge", "") }
                    : Candidate.GetList("edges");
                var actorW = (Walk && PovCamera != null) ? PovCamera.transform.position : (Person != null ? Person.transform.position : Vector3.zero);
                foreach (var rawEk in checkEdges)
                {
                    var edgePts = FreeformWalls.EdgeEndpoints(rawEk?.ToString() ?? "");
                    if (edgePts.Count != 2) continue;
                    var wa = StudioLayout.Ground(new SysVector2(edgePts[0].X, edgePts[0].Y));
                    var wb = StudioLayout.Ground(new SysVector2(edgePts[1].X, edgePts[1].Y));
                    var horizE = edgePts[0].Y == edgePts[1].Y;
                    var minC = (horizE ? Mathf.Min(wa.X, wb.X) : Mathf.Min(wa.Z, wb.Z)) - 0.13f;
                    var maxC = (horizE ? Mathf.Max(wa.X, wb.X) : Mathf.Max(wa.Z, wb.Z)) + 0.13f;
                    if ((horizE && actorW.x >= minC && actorW.x <= maxC && Mathf.Abs(actorW.z - wa.Z) < 0.13f)
                        || (!horizE && actorW.z >= minC && actorW.z <= maxC && Mathf.Abs(actorW.x - wa.X) < 0.13f))
                        return "founder_here";
                    if (Sim.Phase <= 8 && Crew != null)
                    {
                        foreach (var w in Crew.Records)
                        {
                            if (w.GetString("mode", "away") == "away") continue;
                            var wx = (float)w.GetDouble("x", 0.0);
                            var wz = (float)w.GetDouble("z", 0.0);
                            if ((horizE && wx >= minC && wx <= maxC && Mathf.Abs(wz - wa.Z) < 0.13f)
                                || (!horizE && wz >= minC && wz <= maxC && Mathf.Abs(wx - wa.X) < 0.13f))
                                return "worker_here";
                        }
                    }
                }
                return "";
            }

            if (op == "room" || op == "add_room" || op == "resize_room" || op == "remove_room"
                || op == "put" || op == "move" || op == "install")
            {
                var proposed = StudioLayout.Draft(Data());
                var order = Candidate.Duplicate(true);
                if (op == "room" || ((op == "put" || op == "move" || op == "install")
                    && (Candidate.GetString("kind", "") == "rack" || Candidate.GetString("kind", "") == "ac")))
                {
                    order["freeform"] = 1;
                }
                if (!StudioLayout.Apply(proposed, order, Sim.Cash)) return "occupied";
                var actor = (Walk && PovCamera != null) ? PovCamera.transform.position : (Person != null ? Person.transform.position : Vector3.zero);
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

        private void BulldozeAddItem(string id, List<string> targetItems)
        {
            var items = Data().GetDict("items");
            if (!items.ContainsKey(id) || StudioLayout.Owned(id)) return;
            var actualId = id;
            var it = items.GetDict(actualId);
            if (it.GetString("kind", "") == "chair" && !string.IsNullOrEmpty(it.GetString("desk", "")))
                actualId = it.GetString("desk", "");
            if (StudioLayout.Owned(actualId) || !items.ContainsKey(actualId)) return;
            if (!targetItems.Contains(actualId)) targetItems.Add(actualId);
            if (items.GetDict(actualId).GetString("kind", "") == "desk")
            {
                foreach (var kv in items)
                {
                    if (kv.Value is Dictionary<string, object> sub && sub.GetString("desk", "") == actualId
                        && sub.GetString("kind", "") != "chair" && !StudioLayout.Owned(kv.Key) && !targetItems.Contains(kv.Key))
                    {
                        targetItems.Add(kv.Key);
                    }
                }
            }
        }

        private void BulldozeToggleItem(string id)
        {
            var items = Data().GetDict("items");
            if (!items.ContainsKey(id) || StudioLayout.Owned(id)) return;
            var actualId = id;
            var it = items.GetDict(actualId);
            if (it.GetString("kind", "") == "chair" && !string.IsNullOrEmpty(it.GetString("desk", "")))
                actualId = it.GetString("desk", "");
            if (StudioLayout.Owned(actualId) || !items.ContainsKey(actualId)) return;
            if (BulldozeItems.Contains(actualId))
            {
                BulldozeItems.Remove(actualId);
                if (items.GetDict(actualId).GetString("kind", "") == "desk")
                {
                    foreach (var kv in items)
                    {
                        if (kv.Value is Dictionary<string, object> sub && sub.GetString("desk", "") == actualId)
                            BulldozeItems.Remove(kv.Key);
                    }
                }
            }
            else
            {
                BulldozeAddItem(actualId, BulldozeItems);
            }
        }

        private void BulldozeToggleAt(Vector2 screen)
        {
            var d = Data();
            var items = d.GetDict("items");
            var cam = ActivePlayCamera();
            if (cam != null && StudioSet != null)
            {
                var hitId = StudioSet.Pick(cam.ScreenPointToRay(screen));
                if (!string.IsNullOrEmpty(hitId) && items.ContainsKey(hitId) && !StudioLayout.Owned(hitId))
                {
                    BulldozeToggleItem(hitId);
                    SyncBulldozeCandidate();
                    return;
                }
            }
            var wp = AimPoint(screen);
            if (!IsFinite(wp)) return;
            var oList = StudioLayout.C.GetList("origin");
            var wOrigin = new SysVector2(Convert.ToSingle(oList[0]), Convert.ToSingle(oList[1]));
            var wCs = (float)StudioLayout.C.GetDouble("cell", 0.6);
            var edge = FreeformWalls.NearestEdgeStable(ToSys(wp), wOrigin, wCs, LastHoverEdge);
            if (!string.IsNullOrEmpty(edge) && d.GetDict("walls").ContainsKey(edge))
            {
                var pts = FreeformWalls.EdgeEndpoints(edge);
                if (pts.Count == 2)
                {
                    var mid = (StudioLayout.Ground(new SysVector2(pts[0].X, pts[0].Y)) + StudioLayout.Ground(new SysVector2(pts[1].X, pts[1].Y))) * 0.5f;
                    if (Vector2.Distance(new Vector2(wp.x, wp.z), new Vector2(mid.X, mid.Z)) < 0.45f * wCs)
                    {
                        if (BulldozeWalls.Contains(edge)) BulldozeWalls.Remove(edge);
                        else BulldozeWalls.Add(edge);
                        SyncBulldozeCandidate();
                        return;
                    }
                }
            }
            var fc = StudioLayout.Cell(ToSys(wp));
            if (StudioLayout.WorkFloor(d, fc) && !string.IsNullOrEmpty(FloorTiles.FloorAt(d, new CoreInt2(fc.X, fc.Y))))
            {
                var foundIdx = -1;
                for (var idx = 0; idx < BulldozeFloors.Count; idx++)
                {
                    if (BulldozeFloors[idx] is List<object> pair && pair.Count == 2
                        && Convert.ToInt32(pair[0]) == fc.X && Convert.ToInt32(pair[1]) == fc.Y)
                    {
                        foundIdx = idx;
                        break;
                    }
                }
                if (foundIdx >= 0) BulldozeFloors.RemoveAt(foundIdx);
                else BulldozeFloors.Add(new List<object> { fc.X, fc.Y });
                SyncBulldozeCandidate();
            }
        }

        private Dictionary<string, object> BulldozeCollectRect(Vector2Int a, Vector2Int b)
        {
            var d = Data();
            var wList = new List<string>(BulldozeWalls);
            var fList = new List<object>();
            foreach (var rf in BulldozeFloors)
                if (rf is List<object> p && p.Count == 2) fList.Add(new List<object> { p[0], p[1] });
            var iList = new List<string>(BulldozeItems);

            foreach (var ek in FreeformWalls.WallsInRect(d, ToCoreInt2(a), ToCoreInt2(b)))
                if (!wList.Contains(ek)) wList.Add(ek);

            var seenF = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rf in fList)
                if (rf is List<object> p && p.Count == 2) seenF.Add($"{Convert.ToInt32(p[0])},{Convert.ToInt32(p[1])}");

            foreach (var cc in FloorTiles.RectCells(ToCoreInt2(a), ToCoreInt2(b)))
            {
                var vc = new CoreV2Int(cc.X, cc.Y);
                if (StudioLayout.WorkFloor(d, vc) && !string.IsNullOrEmpty(FloorTiles.FloorAt(d, cc)))
                {
                    var key = $"{cc.X},{cc.Y}";
                    if (seenF.Add(key)) fList.Add(new List<object> { cc.X, cc.Y });
                }
            }

            var loX = Mathf.Min(a.x, b.x);
            var loY = Mathf.Min(a.y, b.y);
            var rectCells = new CoreRect2i(loX, loY, Mathf.Abs(a.x - b.x) + 1, Mathf.Abs(a.y - b.y) + 1);
            foreach (var kv in d.GetDict("items"))
            {
                if (StudioLayout.Owned(kv.Key) || kv.Value is not Dictionary<string, object> it) continue;
                var fp = StudioLayout.Footprint(it);
                var fpRect = new CoreRect2i(fp.Position.X, fp.Position.Y, fp.Size.X, fp.Size.Y);
                if (fpRect.Intersects(rectCells)) BulldozeAddItem(kv.Key, iList);
            }

            if (wList.Count == 0 && fList.Count == 0 && iList.Count == 0) return new Dictionary<string, object>();
            return new Dictionary<string, object>
            {
                ["op"] = "bulldoze",
                ["walls"] = wList.Cast<object>().ToList(),
                ["floors"] = fList,
                ["items"] = iList.Cast<object>().ToList(),
            };
        }

        private void BulldozeAddRect(Vector2Int a, Vector2Int b)
        {
            var col = BulldozeCollectRect(a, b);
            BulldozeWalls.Clear();
            foreach (var ek in col.GetList("walls")) BulldozeWalls.Add(ek?.ToString() ?? "");
            BulldozeFloors.Clear();
            foreach (var rf in col.GetList("floors"))
                if (rf is List<object> p && p.Count == 2) BulldozeFloors.Add(new List<object> { p[0], p[1] });
            BulldozeItems.Clear();
            foreach (var id in col.GetList("items")) BulldozeItems.Add(id?.ToString() ?? "");
            SyncBulldozeCandidate();
        }

        private void SyncBulldozeCandidate()
        {
            if (BulldozeWalls.Count == 0 && BulldozeFloors.Count == 0 && BulldozeItems.Count == 0)
            {
                Candidate.Clear();
                Pinned = false;
            }
            else
            {
                Candidate = new Dictionary<string, object>
                {
                    ["op"] = "bulldoze",
                    ["walls"] = BulldozeWalls.Cast<object>().ToList(),
                    ["floors"] = BulldozeFloors.ToList(),
                    ["items"] = BulldozeItems.Cast<object>().ToList(),
                };
                Pinned = true;
            }
            StudioSet?.Preview(Data(), Candidate, true, true);
            Refresh();
        }

        private string StarterHint()
        {
            var d = Data();
            if (!AreaRent.IsEmptyLot(d)) return "";
            var enclosedCnt = FreeformWalls.DetectRooms(d, typeof(StudioLayout)).Count;
            var hasDesk = false;
            foreach (var v in d.GetDict("items").Values)
            {
                if (v is Dictionary<string, object> it && it.GetString("kind", "") == "desk") { hasDesk = true; break; }
            }
            if (enclosedCnt > 0 && hasDesk) return "";
            var floorCnt = d.GetDict("floors").Count;
            if (floorCnt == 0)
                return Tx("1. Zemin Döşe → 2. Duvar & Kapı Kur → 3. Masa Koy", "1. Lay Floor → 2. Build Walls & Door → 3. Place Desk");
            if (enclosedCnt == 0)
                return Tx("√ Zemin · 2. Duvar & Kapı Kur → 3. Masa Koy", "√ Floor · 2. Build Walls & Door → 3. Place Desk");
            return Tx("√ Zemin · √ Oda · 3. Masa Koy", "√ Floor · √ Room · 3. Place Desk");
        }

        private void TriggerPlaceJuice(Dictionary<string, object> cmd, HashSet<string> prevIds)
        {
            if (StudioSet == null || cmd == null || cmd.Count == 0) return;
            var op = cmd.GetString("op", "");
            if (op != "put" && op != "install" && op != "move" && op != "wall" && op != "add_wall"
                && op != "set_wall" && op != "box_room" && op != "room" && op != "add_room"
                && op != "door" && op != "window" && op != "set_door" && op != "set_window" && op != "paint_walls")
                return;

            GameObject targetNode = null;
            var pos = Vector3.zero;
            var hasPos = false;
            var items = Data().GetDict("items");
            if (op == "put" || op == "install" || op == "move")
            {
                foreach (var kv in StudioSet.Objects)
                {
                    if (!prevIds.Contains(kv.Key))
                    {
                        targetNode = kv.Value;
                        if (items.ContainsKey(kv.Key)) { pos = StudioSet.Center(items.GetDict(kv.Key)); hasPos = true; }
                        break;
                    }
                }
                if (!hasPos && cmd.ContainsKey("id") && items.ContainsKey(cmd.GetString("id", "")))
                {
                    var itemId = cmd.GetString("id", "");
                    StudioSet.Objects.TryGetValue(itemId, out targetNode);
                    pos = StudioSet.Center(items.GetDict(itemId));
                    hasPos = true;
                }
                else if (!hasPos && cmd.GetList("pos").Count >= 2)
                {
                    var pl = cmd.GetList("pos");
                    pos = ToUnity(StudioLayout.Ground(new SysVector2(Convert.ToSingle(pl[0]) + 0.5f, Convert.ToSingle(pl[1]) + 0.5f)));
                    hasPos = true;
                }
            }
            else if (cmd.ContainsKey("edge"))
            {
                var pts = FreeformWalls.EdgeEndpoints(cmd.GetString("edge", ""));
                if (pts.Count == 2)
                {
                    pos = (ToUnity(StudioLayout.Ground(new SysVector2(pts[0].X, pts[0].Y))) + ToUnity(StudioLayout.Ground(new SysVector2(pts[1].X, pts[1].Y)))) * 0.5f;
                    hasPos = true;
                }
            }
            else if (cmd.GetList("rect").Count >= 4)
            {
                var r = cmd.GetList("rect");
                pos = ToUnity(StudioLayout.Ground(new SysVector2(Convert.ToSingle(r[0]) + Convert.ToSingle(r[2]) * 0.5f, Convert.ToSingle(r[1]) + Convert.ToSingle(r[3]) * 0.5f)));
                hasPos = true;
            }
            if (hasPos) StudioSet.PlayPlaceJuice(pos, targetNode);
        }

        public void ConfirmLayout()
        {
            var why = PlacementReason();
            if (Candidate.Count == 0 || !Pinned) return;
            var juiceCmd = Candidate.Duplicate(true);
            var prevIds = StudioSet != null ? new HashSet<string>(StudioSet.Objects.Keys) : new HashSet<string>();
            var op = Candidate.GetString("op", "");
            var trackUndo = Array.IndexOf(UndoBuildOps, op) >= 0;
            Dictionary<string, object> undoSnap = null;
            var prevRooms = trackUndo ? FreeformWalls.DetectRooms(Data(), typeof(StudioLayout)).Count : 0;
            var prevHint = trackUndo ? StarterHint() : "";
            if (trackUndo)
            {
                var dBefore = Data();
                undoSnap = new Dictionary<string, object>
                {
                    ["studio"] = dBefore.Duplicate(true),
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
            var purchase = op == "put" && Sim.Phase <= 8 && Building;
            if (op == "move" || op == "resize_room" || op == "remove_room") Tool = "select";
            ClearDesign();

            var enclosedNewRoom = false;
            var hintChanged = false;
            if (trackUndo)
            {
                var newRooms = FreeformWalls.DetectRooms(Data(), typeof(StudioLayout)).Count;
                if (newRooms > prevRooms)
                {
                    enclosedNewRoom = true;
                    var am = AreaRent.Metrics(Data(), typeof(StudioLayout));
                    StudioNote = FmtD(Tx("Yeni oda tamamlandı · %d m² · $%d/ay", "New room enclosed · %d m² · $%d/mo"), am.GetInt("total_m2", 0), am.GetInt("monthly_rent", 0));
                    NotifyOffice(StudioNote);
                }
                else
                {
                    StudioNote = Tx("Uygulandı", "Applied");
                }
                hintChanged = StarterHint() != prevHint;
            }
            else
            {
                StudioNote = Tx("Uygulandı", "Applied");
            }

            if (trackUndo && !enclosedNewRoom && !hintChanged && OfficeHudRef.Balance != null)
            {
                OfficeHudRef.Balance.text = $"${Sim.Cash}";
                SyncStudio();
                TriggerPlaceJuice(juiceCmd, prevIds);
                UpdateStudioContext();
                return;
            }
            if (purchase && OfficeHudRef.Balance != null)
            {
                OfficeHudRef.Balance.text = $"${Sim.Cash}";
                Crew?.Sync(Sim, true);
                SyncStudio();
                TriggerPlaceJuice(juiceCmd, prevIds);
                UpdateStudioContext();
                return;
            }
            Refresh();
            TriggerPlaceJuice(juiceCmd, prevIds);
        }

        public bool UndoBuild()
        {
            if (_buildUndoStack.Count == 0) return false;
            var snap = _buildUndoStack[_buildUndoStack.Count - 1];
            _buildUndoStack.RemoveAt(_buildUndoStack.Count - 1);
            Sim.Studio = snap.GetDict("studio");
            ModularRacks.DropMissing(Sim.State);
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
            SyncBulldozeCandidate();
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

        public void StartResizeRoom()
        {
            var rm = StudioLayout.RoomById(Data(), SelectedRoom);
            if (rm.Count == 0) return;
            if (Walk) ToggleStudioCam();
            Building = true;
            Tool = "resize_room";
            RoomDoorSide = StudioLayout.RoomDoorSide(rm);
            ClearDesign();
            Refresh();
        }

        public void QueueRemoveRoom()
        {
            if (StudioLayout.RoomById(Data(), SelectedRoom).Count == 0) return;
            Candidate = new Dictionary<string, object> { ["op"] = "remove_room", ["id"] = SelectedRoom };
            Pinned = true;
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

        public void ClickStudio(Vector2 screen)
        {
            var cam = ActivePlayCamera();
            if (cam == null || StudioSet == null) return;
            var ray = cam.ScreenPointToRay(screen);
            var d = Data();
            var items = d.GetDict("items");
            var id = "";

            if (!Building)
            {
                var subject = StudioSet.PickSubject(ray, Crew);
                var subKind = subject.GetString("kind", "");
                if (subKind == "worker")
                {
                    Quick.OpenWorker(this, subject.GetString("id", ""));
                    return;
                }
                if (subKind == "item")
                {
                    id = subject.GetString("id", "");
                    var hit = items.GetDict(id);
                    var hKind = hit.GetString("kind", "");
                    if (hKind == "project_board")
                    {
                        Quick.Clear();
                        SelectedItem = "";
                        Section(0);
                        return;
                    }
                    if (StudioNavigation.SocialKind(hKind) || hKind == "ops_kiosk")
                    {
                        Quick.OpenSocial(this, id);
                        return;
                    }
                    if (hit.Count > 0 && (hKind == "desk" || StudioLayout.MountedKind(hKind)))
                    {
                        Quick.OpenStation(this, hKind == "desk" ? id : hit.GetString("desk", ""));
                        return;
                    }
                }
                if (SceneWork || Arrival != null) return;
                Quick.Clear();
            }
            else
            {
                id = StudioSet.Pick(ray);
            }

            var p = PlaneHit(screen);
            if (!string.IsNullOrEmpty(id) && items.ContainsKey(id))
            {
                SelectedItem = id;
                SelectedRoom = "";
                var e = items.GetDict(id);
                var eKind = e.GetString("kind", "");
                if (Building && eKind == "pc") SelectedItem = e.GetString("desk", "");
                if (!Building && StudioOwnedProps.Fixture(eKind))
                {
                    InspectedFixture = "";
                    InspectFixture(id);
                }
                else if (!Building && eKind == "coffee" && Sim.Phase <= 8)
                {
                    TakeBreak(id);
                }
                else
                {
                    Refresh();
                }
            }
            else if (IsFinite(p))
            {
                if (!Building && !Unified() && Sim.Founder.Count == 0 && p.z < -0.55f && p.x > -2.95f && p.x < -0.52f)
                {
                    StartSceneWork();
                }
                else if (!Building && !Walk && ConfirmAction == "")
                {
                    SelectedItem = "";
                    SelectedRoom = "";
                    WalkToPoint(p, true);
                    Refresh();
                }
                else
                {
                    var c = StudioLayout.Cell(ToSys(p));
                    SelectedItem = "";
                    SelectedRoom = "";
                    if (StudioLayout.WorkFloor(d, c))
                    {
                        foreach (var kv in items)
                        {
                            if (kv.Value is Dictionary<string, object> it && StudioLayout.Footprint(it).Contains(c))
                            {
                                SelectedItem = kv.Key;
                                break;
                            }
                        }
                    }
                    if (string.IsNullOrEmpty(SelectedItem))
                    {
                        var rm = StudioLayout.RoomAt(d, c);
                        if (rm.Count > 0) SelectedRoom = rm.GetString("id", "");
                    }
                    Refresh();
                }
            }
        }

        public bool Unified() => PlayingSession && Stage != "title" && Stage != "create" && Data().GetInt("scope", 0) == 1;

        public void InspectFixture(string id)
        {
            var items = Data().GetDict("items");
            if (!items.ContainsKey(id)) return;
            var e = items.GetDict(id);
            var at = (Walk && PovCamera != null)
                ? new Vector3(PovCamera.transform.position.x, 0f, PovCamera.transform.position.z)
                : (Person != null ? Person.transform.position : Vector3.zero);
            var targetSys = StudioNavigation.ServiceSpot(Data(), ToSys(at), e, Annex != null && Annex.activeSelf);
            var blocked = TextReason("no_facility_route");
            if (!float.IsFinite(targetSys.X) || !float.IsFinite(targetSys.Y) || !float.IsFinite(targetSys.Z))
            {
                NotifyOffice(blocked);
                Refresh();
                return;
            }
            var target = ToUnity(targetSys);
            if (Walk)
            {
                if (Vector3.Distance(at, target) > 0.88f)
                {
                    NotifyOffice(Tx("Cihazın servis yüzüne yaklaş.", "Approach the service side of the device."));
                    Refresh();
                    return;
                }
                FixtureArrival(id);
            }
            else
            {
                Go(target, () => FixtureArrival(id), blocked);
                Refresh();
            }
        }

        private void FixtureArrival(string id)
        {
            var items = Data().GetDict("items");
            if (!items.ContainsKey(id) || Stage != "play" || Building) return;
            var e = items.GetDict(id);
            InspectedFixture = id;
            if (!Walk && Person != null && StudioSet != null)
            {
                var to = StudioSet.Center(e) - Person.transform.position;
                if (new Vector2(to.x, to.z).sqrMagnitude > 0.0001f)
                    Person.transform.localEulerAngles = new Vector3(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f);
            }
            var kind = e.GetString("kind", "");
            StudioNote = ProductName(kind) + " · " + Tx("Yerinde incelendi", "Inspected on site");
            NotifyOffice(StudioNote);
            Refresh();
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
            var extra = Annex != null && Annex.activeSelf;
            var pathSys = snap
                ? StudioNavigation.ClickWalkPath(d, ToSys(Person.transform.position), ToSys(flat), extra, 1.25f)
                : StudioNavigation.InteractionPath(d, ToSys(Person.transform.position), ToSys(flat), extra);
            if (pathSys.Count == 0)
            {
                CancelWalk();
                if (FounderAnimator != null && FounderAnimator.gameObject.activeInHierarchy) { FounderAnimator.speed = 1f; FounderAnimator.Play("Idle"); }
                StudioNote = Tx("Bu noktaya yürünemiyor", "Cannot walk to this spot");
                NotifyOffice(StudioNote);
                return false;
            }
            var unityPath = pathSys.Select(ToUnity).ToList();
            Go(unityPath[unityPath.Count - 1], null, "", false, unityPath);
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
            Orbit.MovePov(PovCamera, proposed, Data(), Annex != null && Annex.activeSelf);
        }

        public Light SunLight => NightLight;

        public void OfficeAction(string action)
        {
            if (LaunchPending() || CompanyEvents.Pending(Sim.State)) return;
            if ((action == "next" || action == "team" || action == "off" || action == "founder" || action == "tech"
                || action == "saas_none" || action == "saas_founder" || action == "saas_expert" || action == "saas_host")
                && CompanyEvents.Due(Sim.State))
            {
                if (CompanyEvents.Trigger(Sim.State))
                {
                    if (Stage == "company") Nav("play");
                    Refresh();
                    return;
                }
            }
            var before = Sim.Cash;
            switch (action)
            {
                case "activate":
                    Sim.Activate(true);
                    break;
                case "rent":
                case "wait":
                    Sim.CapacityDecision(action == "rent");
                    break;
                case "sys":
                    Sim.Hire();
                    break;
                case "dev":
                    Sim.RecruitDeveloper();
                    break;
                case "team":
                    StopDesk();
                    if (Sim.Phase == 3)
                    {
                        OfficeClock.StartNight(Sim.State, 0, !CalmVariant());
                    }
                    else if (Sim.Phase == 4)
                    {
                        Sim.OpenTeamDay();
                        Sim.Office["minute"] = OfficeClock.Open;
                    }
                    Evening = false;
                    break;
                case "evening":
                    Evening = !Evening;
                    break;
                case "backup":
                    Sim.BuyBackup(1);
                    break;
                case "restore":
                    Sim.BuyBackup(2);
                    break;
                case "off":
                case "founder":
                case "tech":
                {
                    StopDesk();
                    var mode = action == "off" ? 0 : (action == "founder" ? 1 : 2);
                    if (OfficeClock.StartNight(Sim.State, mode, !CalmVariant())) Evening = false;
                    break;
                }
                case "morning":
                    OfficeClock.AcknowledgeNight(Sim.State);
                    break;
                case "saas_morning":
                    if (Sim.Phase == 8 && !Sim.Office.ContainsKey("night")) Sim.Office.Remove("night_report");
                    break;
                case "overtime":
                    if (OfficeClock.OvertimeQuote(Sim.State).GetBool("available", false)) ConfirmAsk("overtime");
                    return;
                case "saas_continue":
                    Evening = !Evening;
                    break;
                case "next":
                case "saas_none":
                case "saas_founder":
                case "saas_expert":
                case "saas_host":
                {
                    StopDesk();
                    var policy = action == "saas_none" ? 0 : (action == "saas_founder" ? 1 : (action == "saas_expert" ? 2 : -1));
                    var choice = policy >= 0 ? "saas_continue" : (action == "next" ? "" : action);
                    if (!OfficeClock.NextDay(Sim.State, choice, Math.Max(0, policy)))
                    {
                        NotifyOffice(Tx("Bordro için kasa yetersiz", "Insufficient cash for payroll"));
                    }
                    else
                    {
                        Evening = false;
                        WorkingDesk = "";
                        TitlePose(false);
                        Walk = false;
                        FrameOffice();
                    }
                    break;
                }
                default:
                    Sim.CompanyAction(action);
                    break;
            }
            if (Sim.Cash != before && action != "next" && action != "saas_continue" && action != "saas_host")
            {
                var diff = Sim.Cash - before;
                NotifyOffice(Tx("Kasa değişimi  ", "Cash change  ") + $"{(diff >= 0 ? "+" : "")}{diff} USD");
            }
            if (Stage == "company" && (action == "next" || action == "saas_none" || action == "saas_founder"
                || action == "saas_expert" || action == "saas_host" || action == "team"
                || action == "off" || action == "founder" || action == "tech" || action == "morning"))
            {
                Nav("play");
                return;
            }
            Refresh();
        }

        public void RequestCancel()
        {
            if (OfficeClock.Penalty(Sim.State) > 0) ConfirmAsk("cancel_job");
        }

        public void AcceptBoardJob(string id)
        {
            if (Stage != "company" || Area != 0 || GettingUp) return;
            if (Sim.Founder.Count > 0 && UsableDesk("") == "" && !HasProjectStaff()) return;
            if (!ContractBoard.Accept(Sim.State, id)) return;
            Nav("play");
            if (HasProjectStaff())
            {
                NotifyOffice(Tx("Ekip işi üstlendi. Katılmak için boş bir PC seç.", "Team assigned. Select a free PC to join in."));
                Refresh();
            }
            else
            {
                StartSceneWork(WorkingDesk);
            }
        }

        public void RefreshArea()
        {
            var d = Data();
            AreaReport = StationTemplates.Preview(d, Candidate, Sim.Cash);
            var cands = AreaReport.GetList("candidates");
            var repReason = AreaReport.GetString("reason", "");
            var actor = Person != null ? Person.transform.position : Vector3.zero;
            foreach (var rawSpot in cands)
            {
                if (rawSpot is not Dictionary<string, object> spot) continue;
                if (spot.GetString("reason", "") != "") continue;
                var item = new Dictionary<string, object>
                {
                    ["kind"] = spot.GetString("kind", "desk"),
                    ["pos"] = spot.GetList("pos"),
                    ["rot"] = spot.GetInt("rot", 0),
                };
                var obstacle = new Dictionary<string, object>
                {
                    ["room"] = new List<object>(),
                    ["items"] = new Dictionary<string, object> { ["preview"] = item },
                };
                if (StudioLayout.Obstructed(obstacle, ToSys(actor), ToSys(actor)))
                {
                    spot["reason"] = "founder_here";
                }
                else if (Sim.Phase <= 8 && Crew != null)
                {
                    foreach (var employee in Crew.Records)
                    {
                        var empPos = new SysVector3((float)employee.GetDouble("x", 0.0), 0f, (float)employee.GetDouble("z", 0.0));
                        if (employee.GetString("mode", "away") != "away" && StudioLayout.Obstructed(obstacle, empPos, empPos))
                        {
                            spot["reason"] = "worker_here";
                            break;
                        }
                    }
                }
                var sr = spot.GetString("reason", "");
                if (sr != "" && repReason == "") repReason = sr;
            }
            if (repReason == "") repReason = Sim.StudioReason(Candidate);
            AreaReport["reason"] = repReason;
            StudioSet?.PreviewArea(d, Candidate, AreaReport);
            UpdateStudioContext(repReason);
        }

        public bool FounderUsingDesk(string deskId)
            => !string.IsNullOrEmpty(deskId) && (deskId == ApproachingDesk || (deskId == WorkingDesk && (Working || SceneWork)));

        public bool ReleaseReservedDesk()
        {
            var id = !string.IsNullOrEmpty(ApproachingDesk) ? ApproachingDesk : WorkingDesk;
            if (!FounderUsingDesk(id) || OfficeClock.FounderStationFree(Sim.State, id)) return false;
            var wasSeated = Working || SceneWork;
            StopDesk();
            WorkingDesk = "";
            if (wasSeated && Person != null)
            {
                var layout = Data();
                var at = Person.transform.position;
                var extra = Annex != null && Annex.activeSelf;
                var stand = false;
                var baseYaw = Person.transform.localEulerAngles.y * Mathf.Deg2Rad;
                foreach (var length in new[] { 0.70f, 0.52f, 0.36f })
                {
                    for (var i = 0; i < 12; i++)
                    {
                        var ang = baseYaw + Mathf.PI + Mathf.PI * 2f * i / 12f;
                        var dir = new Vector3(-Mathf.Sin(ang), 0f, -Mathf.Cos(ang));
                        var dest = at + dir * length;
                        if (StudioNavigation.Open(layout, ToSys(at), ToSys(dest), extra))
                        {
                            Person.transform.position = dest;
                            stand = true;
                            break;
                        }
                    }
                    if (stand) break;
                }
            }
            NotifyOffice(Tx("Masa çalışan vardiyasına geçti.", "This desk is now reserved for staff."));
            return true;
        }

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
                if (Paper != null && Paper.Find("BankruptcyOverlay") == null) Refresh();
                return;
            }
            if (PlayingSession && Sim.InsolvencyBook.Count > 0)
            {
                var ins = Sim.InsolvencyBook;
                var recDay = ins.GetInt("recovered_day", 0);
                var curDay = Sim.Office.Count > 0 ? Sim.Office.GetInt("day", Sim.Day) : Sim.Day;
                if (recDay == curDay && recDay > _insolvencyRecoveredSeen && ins.GetInt("days_in_distress", 0) == 0)
                {
                    _insolvencyRecoveredSeen = recDay;
                    NotifyOffice(Tx("Likidite toparlandı — konkordato süreci kapandı", "Liquidity restored — insolvency watch cleared"));
                    Refresh();
                }
                var resNames = ins.GetList("resigned_names");
                if (resNames.Count > _insolvencyResignedSeen)
                {
                    _insolvencyResignedSeen = resNames.Count;
                    var lastWho = resNames[resNames.Count - 1]?.ToString() ?? "";
                    NotifyOffice(string.Format(Tx("{0} ödenmemiş maaş ve stres nedeniyle istifa etti.", "{0} resigned due to unpaid wages and distress."), lastWho));
                    Refresh();
                }
            }
            if (ScenarioPending())
            {
                FreezeFounderStride();
                if (Paper != null && Paper.Find("ScenarioResult") == null) Refresh();
                return;
            }
            if (ProductSetup.IsOpen(this))
            {
                FreezeFounderStride();
                if (Paper != null && Paper.Find(ProductSetup.Panel) == null) Refresh();
                return;
            }
            if (Garage.Active(this) || Garage.Resume(this) || Garage.Offer(this))
            {
                Garage.Tick(this, delta);
                return;
            }
            if (Launch.Active(this) || Launch.Offer(this))
            {
                Launch.Tick(this, delta);
                return;
            }
            if (LaunchPending())
            {
                FreezeFounderStride();
                if (Paper != null && Paper.Find("ProductLaunchCard") == null) Refresh();
                return;
            }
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
                SyncWallView(Walk && Stage == "play");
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

            var eyeBefore = PovCamera != null ? PovCamera.transform.position : Vector3.zero;
            if (Walk && PovCamera != null)
            {
                Orbit.TickPov(PovCamera, delta, Data(), Annex != null && Annex.activeSelf, allowMouseLook: !Building && ConfirmAction == "");
                ViewPitch = Orbit.PovPitch;
                CursorYaw = Orbit.PovYaw;
                var stride = Vector2.Distance(new Vector2(PovCamera.transform.position.x, PovCamera.transform.position.z), new Vector2(eyeBefore.x, eyeBefore.z));
                if (stride > 0.00001f) FounderStepPhase += stride * 1.8f;
            }
            else
            {
                base.OnTick(delta);
            }
            TickOffice(delta);
            StudioSet.Signals(Data(), Walk && PovCamera != null ? PovCamera.transform.position : (Person != null ? Person.transform.position : Vector3.zero), false);
            AdvanceFounderRoute(delta);
        }

        private bool RetryOrCancelWalk(Dictionary<string, object> layout, bool extra)
        {
            if (SceneWalk && !RouteRerouted && Route.Count > 0)
            {
                RouteRerouted = true;
                var dest = Route[Route.Count - 1];
                var reroute = StudioNavigation.InteractionPath(layout, ToSys(Person.transform.position), ToSys(dest), extra);
                if (reroute.Count > 0 && StudioNavigation.Open(layout, ToSys(Person.transform.position), reroute[0], extra))
                {
                    Route = reroute.Select(ToUnity).ToList();
                    return true;
                }
            }
            CancelWalk();
            if (FounderAnimator != null && FounderAnimator.gameObject.activeInHierarchy) { FounderAnimator.speed = 1f; FounderAnimator.Play("Idle"); }
            NotifyOffice(Tx("Yol kapalı", "Path blocked"));
            Refresh();
            return false;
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
            if (!StudioNavigation.Open(layout, ToSys(Person.transform.position), ToSys(Route[0]), extra))
            {
                if (!RetryOrCancelWalk(layout, extra)) return;
            }
            var remTime = Mathf.Max(0f, delta) * gameSpd;
            while (Route.Count > 0 && remTime > 0.000001f)
            {
                var dt = Mathf.Min(remTime, 1f / 120f);
                remTime -= dt;
                var sysPts = new List<object>(Route.Count);
                foreach (var rp in Route) sysPts.Add(ToSys(rp));
                var lookPt = ToUnity(StudioNavigation.LookAheadPoint(ToSys(Person.transform.position), sysPts, 0.65f));
                var lookVec = lookPt - Person.transform.position;
                lookVec.y = 0f;
                if (lookVec.sqrMagnitude > 0.0004f)
                    Person.transform.localRotation = Quaternion.Slerp(Person.transform.localRotation, Quaternion.LookRotation(lookVec.normalized), 1f - Mathf.Exp(-dt * FounderTurnRate));

                var remDist = Vector3.Distance(Person.transform.position, Route[0]);
                for (var idx = 1; idx < Route.Count; idx++)
                    remDist += Vector3.Distance(Route[idx - 1], Route[idx]);

                var desired = FounderWalkSpeed * (remDist < 0.65f ? Mathf.Clamp(remDist / 0.65f, 0.28f, 1f) : 1f);
                var oldSpeed = WalkSpeed;
                WalkSpeed = Mathf.MoveTowards(WalkSpeed, desired, dt * FounderWalkAccel);
                var budget = dt * (oldSpeed + WalkSpeed) * 0.5f;
                while (Route.Count > 0 && budget > 0.000001f)
                {
                    var wp = Route[0];
                    var stepDist = Vector3.Distance(Person.transform.position, wp);
                    var step = Mathf.Min(Mathf.Min(budget, FounderNavStep), stepDist);
                    var next = stepDist <= step ? wp : Vector3.MoveTowards(Person.transform.position, wp, step);
                    if (!StudioNavigation.Open(layout, ToSys(Person.transform.position), ToSys(next), extra))
                    {
                        if (!RetryOrCancelWalk(layout, extra)) return;
                        continue;
                    }
                    next.y = 0f;
                    Person.transform.position = next;
                    budget -= step;
                    FounderStepPhase += step * 1.8f;
                    if (stepDist <= step) Route.RemoveAt(0);
                }
            }
            if (FounderAnimator != null)
                FounderAnimator.speed = Mathf.Clamp(WalkSpeed / FounderWalkSpeed * 1.8f * Mathf.Pow(gameSpd, 1f / 3f), 0.7f, 3.6f);
            if (Route.Count == 0)
            {
                SceneWalk = false;
                if (FounderAnimator != null && FounderAnimator.gameObject.activeInHierarchy) { FounderAnimator.speed = 1f; FounderAnimator.Play("Idle"); }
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
            if (FounderAnimator != null && FounderAnimator.gameObject.activeInHierarchy) { FounderAnimator.speed = 1f; FounderAnimator.Play("Idle"); }
            if (OfficeChair != null) { var p = OfficeChair.transform.localPosition; p.z = 0.47f; OfficeChair.transform.localPosition = p; }
            if (StudioSet != null && StudioSet.Chair != null) StudioSet.Chair.SetActive(false);
        }

        public bool SyncLiveFeedback(float delta = 0f)
        {
            if (FeedbackLoading || LiveFeedbackRef == null || OfficeAudioRef == null || StudioSet == null) return false;
            var modalOpen = ConfirmAction != "" || ScenarioPending() || LaunchPending() || (EventPending() && !EventHidden);
            var paperPos = Paper != null ? Paper.anchoredPosition : Vector2.zero;
            var paperScale = Paper != null ? Paper.localScale.x : 1f;
            var cues = LiveFeedbackRef.Tick(Sim, delta, PlayingSession, Stage, modalOpen, Walk, Building, Crew, ActivePlayCamera(), Locale == "tr", paperPos, paperScale, OfficeHudRef.ShowEnvironment);
            var active = PlayingSession && Stage == "play" && !Building && ConfirmAction == "" && (Sim.Phase > 8 || Sim.Office.GetInt("speed", 0) > 0);
            var typing = 0;
            var coffee = false;
            var social = new Dictionary<string, object>();
            var fan = -1f;
            var coolingFault = false;
            var camDist = Walk ? 1.8f : Orbit.CurrentSize;
            var ambienceAtt = OfficeAudio.SpatialAttenuation(camDist, false);
            var coffeeAtt = ambienceAtt;
            var fanAtt = 1f;

            if (active && OfficeAudioRef.Available)
            {
                typing = StudioSet.LiveDisplays.Count;
                coffee = CoffeeTime > 0f;
                if (!coffee && Crew != null)
                {
                    var ci = Crew.CoffeeUser;
                    coffee = ci >= 0 && ci < Crew.Records.Count
                        && Crew.Records[ci].GetString("mode", "") == "break"
                        && Crew.Records[ci].GetString("goal", "") == "coffee";
                }
                if (Crew != null)
                {
                    for (var i = 0; i < Crew.Records.Count; i++)
                    {
                        var w = Crew.Records[i];
                        var goal = w.GetString("goal", "");
                        if (w.GetString("mode", "") == "break" && (goal == "sofa" || goal == "snack") && w.ContainsKey("social_id"))
                            social[$"{i}:{w.GetString("social_id", "")}"] = goal;
                    }
                }
                var listener = Walk && PovCamera != null ? PovCamera.transform.position : Orbit.Center;
                var items = Sim.Studio.GetDict("items");
                var bestFanAtt = 0f;
                foreach (var kv in StudioSet.LiveRacks)
                {
                    var reading = kv.Value;
                    if (!reading.GetBool("online", false) || !items.ContainsKey(kv.Key)) continue;
                    var itemD = items.GetDict(kv.Key);
                    var enclosedOutside = !LiveHardware.FanAudible(Sim.Studio, itemD, ToSys(listener));
                    var pos = StudioSet.Center(itemD);
                    var distance = Vector2.Distance(new Vector2(listener.x, listener.z), new Vector2(pos.x, pos.z));
                    var near = 1f - Mathf.SmoothStep(1f, 8.5f, distance);
                    if (near > 0f)
                    {
                        var spAtt = OfficeAudio.SpatialAttenuation(camDist, enclosedOutside);
                        var eff = near * (0.15f + 0.85f * (float)reading.GetDouble("load", 0.0)) * (Walk ? 1f : 0.72f) * spAtt;
                        if (eff > fan)
                        {
                            fan = eff;
                            bestFanAtt = spAtt;
                        }
                        coolingFault = coolingFault || (reading.GetBool("cooling_fault", false) && !enclosedOutside);
                    }
                }
                if (fan >= 0f) fanAtt = Mathf.Max(0.10f, bestFanAtt);

                var bestCoffeeDist = 999f;
                var coffeeOutside = false;
                foreach (var kv in items)
                {
                    if (kv.Value is not Dictionary<string, object> it || it.GetString("kind", "") != "coffee") continue;
                    var cpos = StudioSet.Center(it);
                    var cd = Vector2.Distance(new Vector2(listener.x, listener.z), new Vector2(cpos.x, cpos.z));
                    if (cd < bestCoffeeDist)
                    {
                        bestCoffeeDist = cd;
                        coffeeOutside = !LiveHardware.FanAudible(Sim.Studio, it, ToSys(listener));
                    }
                }
                if (bestCoffeeDist < 999f)
                {
                    var cNear = 1f - Mathf.SmoothStep(1.5f, 10f, bestCoffeeDist);
                    coffeeAtt = Mathf.Clamp(OfficeAudio.SpatialAttenuation(camDist, coffeeOutside) * (0.25f + 0.75f * cNear), 0.08f, 1f);
                }
            }

            var floorId = OfficeStyle.Current(Sim.OfficeStyle).GetString("floor", "wood");
            OfficeAudioRef.UpdateScene(delta, active, typing, coffee, fan, coolingFault, social, floorId,
                new Dictionary<string, object>
                {
                    ["cam_dist"] = camDist,
                    ["coffee_att"] = coffeeAtt,
                    ["ambience_att"] = ambienceAtt,
                    ["fan_att"] = fanAtt,
                });
            if (active)
            {
                if (FounderStepPhase >= 1f)
                {
                    FounderStepPhase %= 1f;
                    OfficeAudioRef.RegisterStep(SceneWalk && Route.Count > 0 ? Mathf.Clamp(WalkSpeed / 1.25f, 0.85f, 1.35f) : 1f, floorId);
                }
                else if (Crew != null)
                {
                    var crewCadence = Crew.ConsumeStepPulse();
                    if (crewCadence > 0f) OfficeAudioRef.RegisterStep(crewCadence, floorId);
                }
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
            return paid && LiveFeedbackRef.gameObject.activeInHierarchy;
        }

        public void ResetOffice()
        {
            Launch.Abort(this);
            _savedCam.Clear();
            _buildUndoStack.Clear();
            LiveFeedbackRef?.ResetSession();
            OfficeAudioRef?.ResetScene();
            Quick.Clear();
            BuildCategory = 2;
            Tool = "box_room";
            ManagementMenu.ResetInventory();
            OfficeHudRef.Notifications.Air = new Dictionary<string, object>();
            ManagementMenu.Category = 0;
            ManagementMenu.Message = "";
            Area = 0;
            StopDesk();
            Walk = false;
            WorkingDesk = "";
            StudioNote = "";
            SiteKey = "";
            InspectedFixture = "";
            if (FounderAnimator != null)
            {
                FounderAnimator.Play("Idle", 0, 0f);
                if (FounderAnimator.gameObject.activeInHierarchy) FounderAnimator.Update(0f);
            }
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
                base.StageActions(outRoot, onlyTeam);
                return;
            }
            if (Sim.Phase == 0 && !onlyTeam) { OpeningJobs(outRoot); return; }
            Body(outRoot, DisplayText.Saved(Sim.Headline));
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
                    && i < Crew.Seats.Count && IsFinite(Crew.Seats[i]))
                {
                    var duty = Crew.DutyFor(i);
                    if (duty == "auto" || duty == "project" || duty == "project_first" || duty == "support_first")
                        return true;
                }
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

        public float WorkRate(bool includeStation = true)
        {
            var rate = 1.0f;
            if (Sim.Founder.Count > 0)
            {
                var job = Sim.Office.GetString("job", "");
                switch (Sim.Founder.GetInt("skill", -1))
                {
                    case 0:
                        if (job == "client" || job == "custom") rate = 1.15f;
                        break;
                    case 1:
                        if (job == "product" || job == "feature") rate = 1.25f;
                        break;
                    case 2:
                        if (job == "support") rate = 1.35f;
                        break;
                }
            }
            if (includeStation && !string.IsNullOrEmpty(WorkingDesk) && Data().GetDict("items").ContainsKey(WorkingDesk))
                rate *= (float)(WorkstationConditions.Measure(Sim.State, WorkingDesk).GetDouble("net_speed", 1.0) * OfficeClock.FounderFocus(Sim.State));
            return rate;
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

            var d = Data();
            var items = d.GetDict("items");
            var target = new Vector3(-1.53f, 0f, -0.34f);
            if (id == "" && items.ContainsKey("legacy_desk")) id = "legacy_desk";
            if (Unified() || Sim.Founder.Count > 0 || items.GetDict(id).ContainsKey("worker"))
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

            var equipped = false;
            foreach (var raw in items.Values)
            {
                if (raw is Dictionary<string, object> e && e.GetString("kind", "") == "pc" && e.GetString("desk", "") == id)
                {
                    equipped = true;
                    break;
                }
            }
            if (equipped && Person != null && items.ContainsKey(id))
            {
                var spotSys = StudioNavigation.SeatSpot(d, ToSys(Person.transform.position), items.GetDict(id), Annex != null && Annex.activeSelf);
                if (!float.IsFinite(spotSys.X) || !float.IsFinite(spotSys.Y) || !float.IsFinite(spotSys.Z))
                {
                    NotifyOffice(Tx("Masaya yol kapalı", "Desk is not reachable"));
                    Refresh();
                    return;
                }
                target = ToUnity(spotSys);
            }
            else
            {
                WorkingDesk = "";
            }

            Toast = "";
            Go(target, SceneJob, Tx("Masaya yol kapalı", "Desk is not reachable"));
            if (Arrival != null) ApproachingDesk = WorkingDesk;
            Refresh();
        }

        private void SceneJob()
        {
            if (ReleaseReservedDesk())
            {
                Refresh();
                return;
            }
            ApproachingDesk = "";
            SceneWork = true;
            var items = Data().GetDict("items");
            if (Person != null)
            {
                if (items.ContainsKey(WorkingDesk))
                {
                    var desk = StudioLayout.Footprint(items.GetDict(WorkingDesk));
                    var look = StudioLayout.Ground(new SysVector2(desk.Position.X + desk.Size.X * 0.5f, desk.Position.Y + desk.Size.Y * 0.5f));
                    var dx = look.X - Person.transform.position.x;
                    var dz = look.Z - Person.transform.position.z;
                    if (dx * dx + dz * dz > 0.0001f)
                        Person.transform.localEulerAngles = new Vector3(0f, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 0f);
                }
                else
                {
                    Person.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
                    if (OfficeChair != null)
                        OfficeChair.transform.localPosition = Person.transform.position + new Vector3(0f, 0f, 0.12f);
                }
            }
            PoseTime = 0.65f;
            FounderAnimator?.Play("Sit");
            Refresh();
        }

        public void PauseOrder()
        {
            StopDesk();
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

        public void TakeBreak(string preferred = "")
        {
            if (Stage != "play" || Building || !OfficeClock.Phases.Contains(Sim.Phase)
                || Sim.Office.GetDouble("minute", 540.0) >= OfficeClock.CloseFor(Sim.State))
                return;
            if (Crew != null)
            {
                if (Crew.CoffeeUser >= 0) { CoffeeBusy(); return; }
                if (Crew.CoffeeUser == -2) return;
            }
            StopDesk();
            if (Walk) ToggleStudioCam();
            SelectedItem = "";
            var target = new Vector3(0.96f, 0f, -0.24f);
            var facing = Mathf.PI;
            var layout = Data();
            var items = layout.GetDict("items");
            var machineId = "";
            var keys = new List<string>(items.Keys);
            keys.Sort(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(preferred) && keys.Contains(preferred))
            {
                keys.Remove(preferred);
                keys.Insert(0, preferred);
            }
            var startAt = Person != null ? ToSys(Person.transform.position) : SysVector3.Zero;
            var extra = Annex != null && Annex.activeSelf;
            foreach (var id in keys)
            {
                var machine = items.GetDict(id);
                if (machine.GetString("kind", "") != "coffee") continue;
                var spotSys = StudioNavigation.InteractionSpot(layout, startAt, machine, extra);
                if (!float.IsFinite(spotSys.X) || !float.IsFinite(spotSys.Y) || !float.IsFinite(spotSys.Z)) continue;
                target = ToUnity(spotSys);
                machineId = id;
                var f = StudioLayout.Footprint(machine);
                var center = StudioLayout.Ground(new SysVector2(f.Position.X + f.Size.X * 0.5f, f.Position.Y + f.Size.Y * 0.5f));
                facing = Mathf.Atan2(center.X - target.x, center.Z - target.z);
                break;
            }
            Go(target, () =>
            {
                if (Person != null) Person.transform.localEulerAngles = new Vector3(0f, facing * Mathf.Rad2Deg, 0f);
                CompanyInventory.CupUsed(Sim.State, machineId);
                CoffeeTime = 8.0f;
                FounderAnimator?.Play("Coffee");
                Refresh();
            }, Tx("Kahve makinesine yol kapalı", "Coffee station is not reachable"), true);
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
                var sitU = 1f - Mathf.Clamp01(PoseTime / 0.65f);
                var slideU = Mathf.SmoothStep(0f, 1f, GettingUp ? 1f - sitU : sitU);
                if (string.IsNullOrEmpty(WorkingDesk) && OfficeChair != null && OfficeChair.activeSelf && Person != null)
                {
                    var baseZ = Person.transform.position.z + 0.12f;
                    var cp = OfficeChair.transform.localPosition;
                    cp.z = Mathf.Lerp(baseZ + 0.22f, baseZ, slideU);
                    OfficeChair.transform.localPosition = cp;
                }
                else if (StudioSet != null && StudioSet.Chair != null && StudioSet.Chair.activeSelf && Person != null)
                {
                    var yaw = Person.transform.localEulerAngles.y * Mathf.Deg2Rad;
                    var backDir = Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, Vector3.up) * Vector3.forward;
                    var seatPos = Person.transform.position - backDir * StudioHardware.ChairSetback;
                    StudioSet.Chair.transform.localPosition = seatPos + backDir * ((1f - slideU) * 0.22f);
                }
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
                    if (!Sim.CompanyAction("work")) NotifyOffice(DisplayText.L(Sim.CompanyReason("work")));
                    StopDesk();
                    Refresh();
                }
                return;
            }
            var d = Sim.Office;
            var before = d.GetDouble("minute", 540.0);
            var cash = Sim.Cash;
            var job = d.GetString("job", "");
            var priorFeature = Sim.FeaturePoints();
            var priorTrust = Sim.Trust;
            var priorQueue = Sim.Queue;
            var priorLoad = Sim.Load;

            var tick = Crew != null
                ? Crew.AdvanceOffice(Sim, delta, Working, WorkRate(false), WorkingDesk)
                : new Dictionary<string, object> { ["minutes"] = OfficeClock.Advance(Sim.State, delta, Working, WorkRate(false), WorkingDesk), ["changed"] = false };
            var minutes = (float)tick.GetDouble("minutes", 0.0);
            var released = ReleaseReservedDesk();
            CalendarLight();

            var changed = tick.GetBool("changed", false)
                || released
                || priorFeature != Sim.FeaturePoints()
                || (before < 600.0 && d.GetDouble("minute", 540.0) >= 600.0 && Sim.CashDays.ContainsKey("previous"));
            if (StartingScenarios.Active(Sim.State) && (priorTrust != Sim.Trust || priorQueue != Sim.Queue || priorLoad != Sim.Load || cash != Sim.Cash))
                changed = true;
            if (Sim.Phase == 8) OfficeClock.Sync(Sim.State);

            if (CoffeeTime > 0f)
            {
                CoffeeTime -= minutes;
                if (CoffeeTime <= 0f)
                {
                    OfficeClock.FounderRest(Sim.State);
                    ReleaseCoffee();
                    if (d.GetString("job", "") != "" && d.GetDouble("minute", 540.0) < OfficeClock.CloseFor(Sim.State))
                        StartSceneWork(WorkingDesk);
                    else FounderAnimator?.Play("Idle");
                    changed = true;
                }
            }

            var closing = before < OfficeClock.CloseFor(Sim.State) && d.GetDouble("minute", 540.0) >= OfficeClock.CloseFor(Sim.State);
            var curMinute = d.GetDouble("minute", 540.0);
            var lunch = curMinute >= 720.0 && curMinute < 780.0;
            if (job != "" && d.GetString("job", "") == "")
            {
                if (cash != Sim.Cash && !SyncLiveFeedback())
                {
                    var diff = Sim.Cash - cash;
                    NotifyOffice(Tx("Tamamlandı  ", "Completed  ") + $"{(diff >= 0 ? "+" : "")}{diff} USD");
                }
                if (SceneWork)
                {
                    Working = false;
                    GettingUp = true;
                    PoseTime = 0.65f;
                    FounderAnimator?.Play("Sit");
                }
                else if (Arrival != null || CoffeeTime > 0f)
                {
                    StopDesk();
                }
                changed = true;
            }
            if (closing)
            {
                StopDesk();
                changed = true;
            }
            if (Working && FounderAnimator != null) FounderAnimator.speed = lunch ? 0f : 1f;
            if (lunch != (before >= 720.0 && before < 780.0)) changed = true;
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
                SunLight.intensity = Mathf.Lerp(0.42f, 0.16f, dark);
                var e = SunLight.transform.localEulerAngles;
                e.y = 25f;
                SunLight.transform.localEulerAngles = e;
            }
            else
            {
                var daylight = Mathf.Sin(Mathf.PI * (t - (float)OfficeClock.Open) / ((float)OfficeClock.Close - (float)OfficeClock.Open));
                ColorUtility.TryParseHtmlString(t > 940f ? "#ffd9b0" : "#fff1de", out var c1);
                ColorUtility.TryParseHtmlString(t > 940f ? "#ffeccf" : "#fff8ec", out var c2);
                SunLight.color = Color.Lerp(c1, c2, daylight);
                SunLight.intensity = Evening ? 0.42f : (0.95f + 0.25f * daylight);
                var e = SunLight.transform.localEulerAngles;
                e.y = Mathf.Lerp(-55f, 25f, (t - (float)OfficeClock.Open) / 540f);
                SunLight.transform.localEulerAngles = e;
            }
            OfficeStyle.ApplyLighting(gameObject, Sim.OfficeStyle, true, SunLight, Courtyard);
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
            if (Stage == "title" || Sim.Phase > 8)
            {
                if (SunLight != null)
                {
                    ColorUtility.TryParseHtmlString("#fff1de", out var tc);
                    SunLight.color = tc;
                    SunLight.intensity = 1.10f;
                    var e = SunLight.transform.localEulerAngles;
                    e.y = -28f;
                    SunLight.transform.localEulerAngles = e;
                }
                OfficeStyle.ApplyLighting(gameObject, Sim.OfficeStyle, true, SunLight, Courtyard);
            }
            if (Sim.Phase <= 9) OfficeClock.Ensure(Sim.State);
            if (!InitializingProfile && PlayingSession && Stage != "title" && Stage != "create") Sim.EnsureLayoutScope();
            if (PlayingSession && (Stage == "play" || Stage == "pause" || Stage == "company")) ReleaseReservedDesk();
            Crew?.Sync(Sim, Stage == "play" || Stage == "pause" || Stage == "company");
            if (FounderAnimator != null)
                FounderAnimator.speed = ((Stage != "play" && Stage != "title") || (Stage == "play" && Sim.Phase <= 8 && (Building || Sim.Office.GetInt("speed", 1) == 0))) ? 0f : 1f;

            base.Render();
            ViewShift.Set(IsoCamera, Stage == "company" ? OfficeManagement.OfficeShift : 0f);
            if (PovCamera != null) OfficeCamera.ApplyPovFov(PovCamera);
            if (Stage == "slots") SlotsPage();
            if (Sim.Phase <= 8 && (Stage == "play" || Stage == "company" || Stage == "pause")) CalendarLight();
            if (Stage == "create") FounderSetup.Draw(this);

            var emptyOffice = (Sim.Founder.Count > 0 && Stage != "title" && !((Stage == "settings" || Stage == "slots") && StageBack == "title"))
                || Stage == "create" || Unified();
            var keyLook = Stage == "create" ? "create" : $"{emptyOffice}:{JsonHelper.Stringify(Sim.Founder)}";
            if (LookKey != keyLook)
            {
                LookKey = keyLook;
                if (StarterProps != null)
                {
                    foreach (var prop in StarterProps)
                    {
                        if (prop != null) prop.SetActive(!emptyOffice);
                    }
                }
                if (OfficeChair != null) OfficeChair.SetActive(!emptyOffice);
                if (Stage != "create") FounderSetup.Paint(this, Sim.Founder.GetInt("color", -1));
            }

            if (Paper != null)
            {
                foreach (var label in Paper.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (label.text != null && label.text.EndsWith("0.7.9"))
                        label.text = label.text.Substring(0, label.text.Length - 5) + DisplayText.VersionLabel();
                }
            }

            SyncStudio();
            if (PlayingSession && !InitializingProfile && (Stage == "play" || Stage == "company") && !LaunchPending() && !EventPending())
                StartingScenarios.Evaluate(Sim.State);
            SyncLiveFeedback();
            if (BankruptcyPending()) BankruptcyOverlay.Draw(this);
            else if (ScenarioPending()) ScenarioPanel.Result(this);
            else if (ProductSetup.IsOpen(this)) ProductSetup.Draw(this);
            else if (Garage.Active(this)) Garage.Draw(this);
            else if (Launch.Active(this)) Launch.Draw(this);
            else if (LaunchPending()) { if (!Launch.Waiting(this)) ProductPortfolioPanel.Launch(this); }
            else if (EventPending()) CompanyEventCard.Draw(this);
            else if (CrisisDrawerOpen) CrisisBanner.DrawOverlay(this);
        }

        public void SyncStudio()
        {
            if (StudioSet == null) return;
            // A new or loaded game is a new Shift; the office has to read that one.
            StudioSet.Sim = Sim;
            StudioSet.gameObject.SetActive(Stage != "title" && Stage != "slots" && Stage != "settings" && Stage != "create");
            var d = Data();
            var isEmptyLot = (Stage == "play" || Stage == "pause" || Stage == "company") && d.GetBool("empty_lot", false);
            if (Courtyard != null) Courtyard.SyncEmptyLot(isEmptyLot);

            var unifiedMode = Unified();
            var showLegacy = !unifiedMode && !isEmptyLot && Sim.Phase >= 10;
            if (GearScene != null) GearScene.gameObject.SetActive(!unifiedMode && showLegacy);
            if (Annex != null)
            {
                for (var i = 0; i < Annex.transform.childCount; i++)
                {
                    var child = Annex.transform.GetChild(i);
                    if (child.name == "LegacyAnnexEquipment") child.gameObject.SetActive(!unifiedMode);
                }
            }
            if (unifiedMode || isEmptyLot)
            {
                if (AnnexChassis != null) AnnexChassis.SetActive(false);
                if (StarterProps != null && isEmptyLot) foreach (var go in StarterProps) if (go != null) go.SetActive(false);
                if (OfficeChair != null && isEmptyLot) OfficeChair.SetActive(false);
            }

            var items = d.GetDict("items");
            var key = $"{JsonHelper.Stringify(d.GetList("room"))}:{d.GetString("room_door_side", "")}:{JsonHelper.Stringify(d.GetDict("rooms"))}:{JsonHelper.Stringify(items)}:{JsonHelper.Stringify(d.GetDict("wings"))}:{JsonHelper.Stringify(d.GetDict("plots"))}:{JsonHelper.Stringify(d.GetDict("walls"))}:{JsonHelper.Stringify(d.GetDict("floors"))}:{isEmptyLot}:{Walk}:{unifiedMode}:{SelectedItem}:{SelectedRoom}:{string.Join(",", StudioOwnedProps.Signature(Sim))}";
            if (key != SiteKey)
            {
                SiteKey = key;
                StudioSet.Draw(d, SelectedItem);
            }
            StudioSet.Signals(d, Person != null ? Person.transform.position : Vector3.zero);
            if (Building && Stage == "play")
            {
                var cop = Candidate.GetString("op", "");
                if (cop == "template_batch" || cop == "place_blueprint" || cop == "copy_bp")
                    StudioSet.PreviewArea(d, Candidate, AreaReport);
                else
                    StudioSet.Preview(d, Candidate, PlacementReason() == "", true);
            }
            var skey = string.Join("|", Sim.OfficeStyle.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}"));
            if (skey != _lastStyleKey) ApplyOfficeStyle();
        }

        public void LegacyTop() => OfficeHudRef.LegacyTop(this);

        public override void Hud()
        {
            if (Sim.Phase <= 8) OfficeHudRef.Top(this);
            else LegacyTop();
            if (!Building) OfficeHudRef.Dock(this);
            OfficeHudRef.Alerts(this);
            if (OfficeHudRef.NotificationsOpened)
            {
                OfficeHudRef.DrawDrawer(this);
                return;
            }
            HudControls();
        }

        public void HudControls()
        {
            var d = Data();
            var items = d.GetDict("items");
            if (Sim.Management.Count > 0 || Sim.Hosts.Count > 0)
            {
                var plantLabel = EquipmentFault() ? Tx("! Tesis: fan arızası", "! Plant: fan fault")
                    : (EquipmentOn() ? Tx("Sabit tesis: klima açık", "Fixed plant: AC on") : Tx("Sabit tesis: klima kapalı", "Fixed plant: AC off"));
                Put(plantLabel, 998, 85, 257, 26, 15, EquipmentFault() ? MenuStyle071.Gold : MenuStyle071.Muted);
            }

            if (!Building && Sim.Phase >= 9 && items.ContainsKey(SelectedItem))
            {
                var selKind = items.GetDict(SelectedItem).GetString("kind", "");
                if (selKind == "office_rack" || selKind == "office_cooler" || selKind == "annex_cooler" || selKind == "annex_extra")
                {
                    var isRack = selKind == "office_rack";
                    var fxTitle = isRack ? Tx("Sunucu kabini", "Server rack") : Tx("İklimlendirme", "Cooling");
                    var fxDesc = isRack ? Tx("Yerleşik ofis kabini", "Installed office rack") : Tx("Tesis servis yüzüne yaklaş", "Approach the service side");
                    if (selKind == "office_rack" && Sim.GearEnabled && Sim.RackTier >= 0)
                        fxDesc = FmtD(Tx("Kabin yuvası: %d", "Rack slots: %d"), EquipmentCatalog.Tiers(1)[Sim.RackTier].GetInt("slots", 0));
                    else if (selKind == "office_cooler" && Sim.GearEnabled && Sim.CoolerTier >= 0)
                        fxDesc = FmtD(Tx("Soğutma: %d", "Cooling: %d"), EquipmentCatalog.Tiers(2)[Sim.CoolerTier].GetInt("cooling", 0));
                    if (SelectedItem == InspectedFixture && StudioNote != "") fxDesc = StudioNote;

                    var fixtureCard = MenuStyle071.Surface(Paper, 853, 183, 404, 108, MenuStyle071.GlassSheet);
                    MenuStyle071.ApplyBoxBorder(fixtureCard.gameObject, MenuStyle071.Hairline, true);
                    fixtureCard.name = "OwnedPlantInspector";
                    Put(fxTitle, 12, 7, 380, 32, 18, MenuStyle071.Head, fixtureCard);
                    var detail = Put(fxDesc, 12, 45, 380, 51, 14, MenuStyle071.Ink, fixtureCard);
                    detail.textWrappingMode = TextWrappingModes.Normal;
                }
            }

            if (Sim.Phase < 9 && !Building && SelectedItem != "" && SelectedItem == InspectedFixture && items.ContainsKey(SelectedItem) && StudioNote != "")
            {
                var inspected = MenuStyle071.Surface(Paper, 20, 104, 414, 44, MenuStyle071.Glass);
                MenuStyle071.ApplyBoxBorder(inspected.gameObject, MenuStyle071.Hairline, true);
                Put(StudioNote, 12, 6, 390, 32, 14, MenuStyle071.Ink, inspected);
            }

            if (!Building && items.ContainsKey(SelectedItem))
            {
                var k = items.GetDict(SelectedItem).GetString("kind", "");
                if (k == "rack" || k == "ac") PhysicalPlantUi.Draw(this, SelectedItem);
            }

            if (Sim.Hosts.Count == 0 && items.ContainsKey(SelectedItem) && items.GetDict(SelectedItem).GetString("kind", "") == "ac")
            {
                var local = items.GetDict(SelectedItem);
                var caption = local.GetBool("fault", false) ? Tx("! Yerel fan provası", "! Local fan drill")
                    : (local.GetBool("power", false) ? Tx("Yerel klima: açık", "Local AC: on") : Tx("Yerel klima: kapalı", "Local AC: off"));
                Put(caption, 998, Sim.Management.Count > 0 ? 151 : 85, 257, 26, 15, local.GetBool("fault", false) ? MenuStyle071.Gold : MenuStyle071.Muted);
            }

            if (Building)
            {
                DrawBuildBar();
            }
            else if (Sim.Phase <= 8 && (Quick.Active() || Sim.Phase == 4 || Sim.Phase == 7 || !items.ContainsKey(SelectedItem)))
            {
                OfficeHudRef.Draw(this);
            }
            else
            {
                if (Sim.Phase == 9 && !items.ContainsKey(SelectedItem) && !Quick.Active() && ConfirmAction == "")
                {
                    FinancePanel.Pulse(this);
                    ManagementMenu.PeriodCard(this, Paper, false);
                    Btn("ReviewHosting", Tx("Hosting fırsatına bak", "Review hosting opportunity"), () => Section(0), 28, 303, 334, 46, true);
                }
                if (Sim.Phase >= 9 && DisplayPrefsGuideVisible && Sim.GuideMode != "hidden" && !items.ContainsKey(SelectedItem) && !Quick.Active() && ConfirmAction == "")
                    OfficeHudRef.MilestoneGuide(this, 23, Sim.Phase == 9 ? 363 : 149, Sim.GuideMode == "collapsed");

                var bottom = MenuStyle071.Surface(Paper, 22, 555, 1236, 54, MenuStyle071.GlassSheet);
                var allowWork = Sim.Phase <= 1 || (Sim.Continued.Count > 0 && Sim.Continued.GetDict("project").Count > 0);
                if (allowWork) Btn("DeskJob", Tx("►  İşe git", "►  Go to work"), () => StartSceneWork(), 8, 7, 157, 40, true, bottom);
                else Btn("DeskJob", Tx("Sonraki iş", "Next action"), () => Section(0), 8, 7, 157, 40, true, bottom);

                if (Sim.Phase == 43)

                if (items.ContainsKey(SelectedItem))
                {
                    var e = items.GetDict(SelectedItem);
                    var ek = e.GetString("kind", "");
                    Put(ProductName(ek), 360, 5, 130, 42, 17, MenuStyle071.Muted, bottom);
                    Btn("MoveObject", Tx("Taşı", "Move"), MoveItem, 491, 7, 106, 40, false, bottom);
                    if (!StudioLayout.Owned(SelectedItem))
                        Btn("RemoveObject", Tx("Kaldır", "Remove"), () => { ToggleBuild(); ChooseTool("select"); RemoveItem(); }, 604, 7, 113, 40, false, bottom);
                    if (ek == "ac" || (Sim.Phase == 8 && Sim.Product && ek == "rack"))
                    {
                        Btn("PowerObject", Tx("Güç", "Power"), PowerItem, 728, 7, 97, 40, false, bottom);
                        Btn("FanTest", e.GetBool("fault", false) ? Tx("Onar", "Repair") : Tx("Arıza testi", "Fault test"), FanDrill, 833, 7, 133, 40, false, bottom);
                    }
                }
                else if (!string.IsNullOrEmpty(StudioNote))
                {
                    Put(StudioNote, 367, 5, 416, 43, 17, MenuStyle071.Gold, bottom);
                }
                Put(Walk ? Tx("WASD  Yürü  ·  Oklar: bak", "WASD  Walk  ·  Arrows: look") : Tx("Tıkla: etkileş  ·  B: inşa", "Click: interact  ·  B: build"), 980, 4, 248, 45, 15, MenuStyle071.Muted, bottom);
            }

            if (!Building && ConfirmAction == "" && Quick.Active()) Quick.Draw(this);
        }

        private static void StyleGlassBuildButton(Button b, bool selected, bool accentRed = false)
        {
            if (b == null) return;
            var normal = selected ? (accentRed ? MenuStyle071.Hex("#B91C1C") : MenuStyle071.Head) : MenuStyle071.GlassSoft;
            var hover = selected ? (accentRed ? MenuStyle071.Hex("#DC2626") : MenuStyle071.Hex("#3D7FE0")) : MenuStyle071.Hex("#E8ECF3");
            var pressed = selected ? (accentRed ? MenuStyle071.Hex("#991B1B") : MenuStyle071.Hex("#24549F")) : MenuStyle071.Hex("#DCE2EC");
            var border = selected ? (accentRed ? MenuStyle071.Hex("#7F1D1D") : MenuStyle071.HeadLip) : MenuStyle071.Border;
            var ink = selected ? MenuStyle071.OnPrimary : MenuStyle071.Ink;
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            var fsize = tmp != null ? Mathf.RoundToInt(tmp.fontSize) : 13;
            MenuStyle071.ApplyButtonColors(b, normal, hover, pressed, MenuStyle071.Hex("#E1E5EC99"), border, ink, MenuStyle071.Hex("#566177"), fsize, true);
        }

        private void DrawBuildBar()
        {
            var d = Data();
            var items = d.GetDict("items");
            var hasStationArea = BuildCategory == 1 && (Tool == "station" || Tool == "area");
            var hasPartsRow = BuildCategory == 1 && (Tool == "parts" || Tool == "desk" || Tool == "pc" || Tool == "monitor");
            var hasEquipModels = BuildCategory == 2 && Sim.Phase == 8 && Sim.Product && (Tool == "rack" || Tool == "ac");
            var hasSelectActions = Tool == "select" && (items.ContainsKey(SelectedItem) || (!string.IsNullOrEmpty(SelectedRoom) && StudioLayout.RoomById(d, SelectedRoom).Count > 0));
            var hasDesigns = BuildCategory == 4 && HasDesigns(Tool);
            var hasMatPills = Tool == "box_room" || Tool == "free_wall" || Tool == "free_door" || Tool == "free_window" || Tool == "floor_paint" || hasDesigns;
            var hasPillRow = hasMatPills || hasPartsRow || hasStationArea || hasEquipModels || hasSelectActions;
            var height = hasPillRow ? 150 : 112;

            var tools = MenuStyle071.Surface(Paper, 22, 712 - height, 1236, height, MenuStyle071.GlassSheet);
            MenuStyle071.ApplyBoxBorder(tools.gameObject, MenuStyle071.Hairline, true);
            tools.name = "BuildPalette";

            const int pillY = 6;
            var rowY = hasPillRow ? 44 : 6;
            var catY = height - 66;
            var bottomY = height - 26;

            // Bottom main category strip
            string[] catNames = { Tx("Yapı", "Build"), Tx("İstasyon", "Station"), Tx("Ekipman", "Equipment"), Tx("Araçlar", "Tools"), Tx("Dekor", "Decor") };
            int[] catWidths = { 128, 136, 148, 132, 128 };
            string[] catSymbols = { "room", "station", "rack", "select", "painting" };
            var catX = 10;
            foreach (var i in new[] { 0, 1, 2, 4, 3 })
            {
                var idx = i;
                var selCat = Tool != "bulldoze" && BuildCategory == i;
                var tab = Btn($"BuildCat{i}", catNames[i], () => SelectBuildGroup(idx), catX, catY, catWidths[i], 32, false, tools);
                MenuStyle071.ActionBtn(tab, catWidths[i], 32, selCat, 13, "light", catSymbols[i]);
                StyleGlassBuildButton(tab, selCat);
                catX += catWidths[i] + 6;
            }
            var bdSel = Tool == "bulldoze";
            var bdBtn = Btn("BuildBulldoze", Tx("Sil", "Bulldoze"), () => ChooseTool("bulldoze"), catX, catY, 128, 32, false, tools);
            MenuStyle071.ActionBtn(bdBtn, 128, 32, bdSel, 13, "light", "bulldoze");
            StyleGlassBuildButton(bdBtn, bdSel, true);

            var exitBtn = Btn("BuildHUD", Tx("Çık [B]", "Exit [B]"), ToggleBuild, 1090, catY, 136, 32, false, tools);
            MenuStyle071.ActionBtn(exitBtn, 136, 32, false, 13, "soft");
            StyleGlassBuildButton(exitBtn, false);

            // Middle sub-tool strip
            if (Tool == "bulldoze")
            {
                var wc = Candidate.Count > 0 ? Candidate.GetList("walls").Count : 0;
                var fc = Candidate.Count > 0 ? Candidate.GetList("floors").Count : 0;
                var ic = Candidate.Count > 0 ? Candidate.GetList("items").Count : 0;
                var rf = Candidate.Count > 0 ? -Sim.StudioAmount(Candidate) : 0;
                var sumTxt = FmtD(Tx("Seçili: %d duvar, %d zemin, %d eşya · İade: $%d", "Selected: %d walls, %d floors, %d items · Refund: $%d"), wc, fc, ic, Math.Max(0, rf));
                var sumLbl = Put(sumTxt, 14, rowY + 6, 860, 24, 14, MenuStyle071.Ink, tools);
                sumLbl.name = "BulldozeSummary";
                sumLbl.overflowMode = TextOverflowModes.Ellipsis;

                var bClr = Btn("BulldozeClear", Tx("Temizle [Esc]", "Clear [Esc]"), ClearBulldozeSelection, 886, rowY, 160, 36, false, tools);
                MenuStyle071.ActionBtn(bClr, 160, 36, false, 13, "soft");
                StyleGlassBuildButton(bClr, false);
                bClr.interactable = Candidate.Count > 0;

                var bDel = Btn("BulldozeConfirm", Tx("Sil [Del]", "Delete [Del]"), ConfirmLayout, 1054, rowY, 172, 36, true, tools);
                MenuStyle071.ActionBtn(bDel, 172, 36, true, 13, "soft");
                StyleGlassBuildButton(bDel, true, true);
                bDel.interactable = Candidate.Count > 0;
            }
            else
            {
                if (BuildCategory == 0)
                {
                    var stNames = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["box_room"] = Tx("Oda Çiz", "Box Room"),
                        ["free_wall"] = Tx("Duvar", "Wall"),
                        ["free_door"] = Tx("Kapı", "Door"),
                        ["free_window"] = Tx("Pencere", "Window"),
                        ["floor_paint"] = Tx("Zemin", "Floor"),
                    };
                    for (var i = 0; i < BuildGroups[0].Length; i++)
                    {
                        var k = BuildGroups[0][i];
                        var selT = Tool == k;
                        var tb = Btn("Tool" + k, stNames[k], () => ChooseTool(k), 10 + i * 182, rowY, 176, 36, false, tools);
                        MenuStyle071.ActionBtn(tb, 176, 36, selT, 13, "soft", k);
                        StyleGlassBuildButton(tb, selT);
                    }
                }
                else if (BuildCategory == 1)
                {
                    Station.Draw(this, tools, rowY, hasStationArea ? pillY : -1);
                    var psel = Tool == "parts" || Tool == "desk" || Tool == "pc" || Tool == "monitor";
                    var pb = Btn("Toolparts", Tx("Parçalar", "Parts"), () => ChooseTool("parts"), 568, rowY, 164, 36, false, tools);
                    MenuStyle071.ActionBtn(pb, 164, 36, psel, 13, "soft", "parts");
                    StyleGlassBuildButton(pb, psel);
                    if (hasStationArea) Station.AreaControls(this, tools, pillY);
                    if (hasPartsRow)
                    {
                        Station.Accessories(this, tools, pillY);
                        if (Tool == "desk" || Tool == "pc" || Tool == "monitor")
                        {
                            string[] models = Tool == "desk"
                                ? new[] { Tx("Ahşap", "Wood"), Tx("Beyaz", "White"), Tx("Grafit", "Graphite") }
                                : new[] { Tx("Tek", "Single"), Tx("Geniş", "Wide"), Tx("Çift", "Dual") };
                            for (var i = 0; i < 3; i++)
                            {
                                var mi = i;
                                var mtxt = $"{models[i]} ${StudioLayout.Price(Tool, i)}";
                                var mb = Btn($"Model{i}", mtxt, () => PickModel(mi), 638 + i * 198, pillY, 192, 30, false, tools);
                                MenuStyle071.ActionBtn(mb, 192, 30, Tier == i, 12, "soft", Tool);
                                StyleGlassBuildButton(mb, Tier == i);
                            }
                        }
                    }
                }
                else if (BuildCategory == 2 || BuildCategory == 4)
                {
                    var group = BuildGroups[BuildCategory];
                    var toolW = BuildCategory == 4 ? 148 : 115;
                    var eqShort = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["rack"] = "Rack",
                        ["ac"] = Tx("Klima", "AC"),
                        ["coffee"] = Tx("Kahve", "Coffee"),
                        ["sofa"] = Tx("Kanepe", "Sofa"),
                        ["meeting"] = Tx("Toplantı", "Meeting"),
                        ["plant"] = Tx("Bitki", "Plant"),
                        ["snack"] = Tx("Atıştırma", "Snacks"),
                        ["kitchen"] = Tx("Mutfak", "Kitchen"),
                        ["toilet"] = Tx("Tuvalet", "Toilet"),
                        ["painting"] = Tx("Tablo", "Painting"),
                        ["rug"] = Tx("Halı", "Rug"),
                        ["bookshelf"] = Tx("Kitaplık", "Bookshelf"),
                        ["floor_lamp"] = Tx("Lambader", "Floor lamp"),
                        ["wall_lamp"] = Tx("Aplik", "Wall lamp"),
                    };
                    for (var i = 0; i < group.Length; i++)
                    {
                        var k = group[i];
                        var selT = Tool == k;
                        var eb = Btn("Tool" + k, eqShort[k], () => ChooseTool(k), 10 + i * toolW, rowY, toolW - 4, 36, false, tools);
                        MenuStyle071.ActionBtn(eb, toolW - 4, 36, selT, 12, "soft", k);
                        StyleGlassBuildButton(eb, selT);
                    }
                    if (hasDesigns)
                    {
                        for (var i = 0; i < 3; i++)
                        {
                            var di = i;
                            var design = Btn($"Model{i}", $"{DesignName(Tool, i)} · ${StudioLayout.Price(Tool, i)}", () => PickModel(di), 10 + i * 248, pillY, 240, 30, false, tools);
                            MenuStyle071.ActionBtn(design, 240, 30, Tier == i, 12, "soft");
                            StyleGlassBuildButton(design, Tier == i);
                        }
                    }
                    if (hasEquipModels)
                    {
                        string[] variants = Tool == "rack"
                            ? new[] { Tx("Kompakt kabin · 4U", "Compact rack · 4U"), Tx("Endüstriyel kabin · 8U", "Industrial rack · 8U") }
                            : new[] { "Duvar kliması", "Kule tipi klima" };
                        for (var i = 0; i < variants.Length; i++)
                        {
                            var vi = i;
                            var vtxt = $"{DisplayText.L(variants[i])} · ${StudioLayout.Price(Tool, i)}";
                            var vb = Btn($"Model{i}", vtxt, () => PickModel(vi), 10 + i * 288, pillY, 280, 30, false, tools);
                            MenuStyle071.ActionBtn(vb, 280, 30, Tier == i, 12, "soft");
                            StyleGlassBuildButton(vb, Tier == i);
                        }
                    }
                }
                else if (BuildCategory == 3)
                {
                    (string k, string lbl)[] tlNames =
                    {
                        ("select", Tx("Seç / Taşı", "Select / Move")),
                        ("copy_bp", Tx("Kopyala", "Copy")),
                        ("place_bp", Tx("Yapıştır", "Paste")),
                    };
                    for (var i = 0; i < tlNames.Length; i++)
                    {
                        var k = tlNames[i].k;
                        var selT = Tool == k;
                        var tb = Btn("Tool" + k, tlNames[i].lbl, () => ChooseTool(k), 10 + i * 182, rowY, 176, 36, false, tools);
                        MenuStyle071.ActionBtn(tb, 176, 36, selT, 13, "soft", k);
                        StyleGlassBuildButton(tb, selT);
                    }
                    var styleBtn = Btn("StyleOpenBtn", DisplayText.L("Stil"), () => ToggleStylePanel(), 10 + 3 * 182, rowY, 176, 36, false, tools);
                    MenuStyle071.ActionBtn(styleBtn, 176, 36, StyleOpen, 13, "soft", "palette");
                    StyleGlassBuildButton(styleBtn, StyleOpen);
                }

                // Upper compact material / type selector pills
                if (Tool == "box_room" || Tool == "free_wall")
                {
                    var wtypes = FreeformWalls.WallTypes;
                    var wPw = Mathf.FloorToInt(1210f / Mathf.Max(1, wtypes.Count)) - 6;
                    for (var i = 0; i < wtypes.Count; i++)
                    {
                        var wt = wtypes[i];
                        var wsp = FreeformWalls.WallSpec(wt);
                        var wlbl = $"{Tx(wsp.GetString("name_tr", wt), wsp.GetString("name_en", wt))} · ${wsp.GetInt("cost", 25)}";
                        var wsel = FreeWallType == wt;
                        var wb = Btn("WallType" + wt, wlbl, () =>
                        {
                            FreeWallType = wt;
                            FreeWallKind = wsp.GetString("kind", "office");
                            ClearDesign();
                            Refresh();
                        }, 10 + i * (wPw + 6), pillY, wPw, 30, false, tools);
                        MenuStyle071.ActionBtn(wb, wPw, 30, wsel, 12, "soft");
                        StyleGlassBuildButton(wb, wsel);
                    }
                }
                else if (Tool == "free_window")
                {
                    for (var i = 0; i < WindowSpans.Length; i++)
                    {
                        var span = WindowSpans[i];
                        var wname = span == 1 ? Tx("Tek pencere · 0,6 m", "Single window · 0.6 m") : span == 3 ? Tx("Geniş pencere · 1,8 m", "Wide window · 1.8 m") : Tx("Cam cephe · 3 m", "Window wall · 3 m");
                        var wsel = WindowSpan == span;
                        var wb = Btn($"WindowSpan{span}", $"{wname} · ${span * FreeformWalls.WindowCost}", () =>
                        {
                            WindowSpan = span;
                            ClearDesign();
                            Refresh();
                        }, 10 + i * 248, pillY, 240, 30, false, tools);
                        MenuStyle071.ActionBtn(wb, 240, 30, wsel, 12, "soft");
                        StyleGlassBuildButton(wb, wsel);
                    }
                }
                else if (Tool == "free_door")
                {
                    var dtypes = FreeformWalls.DoorTypes;
                    for (var i = 0; i < dtypes.Count; i++)
                    {
                        var dt = dtypes[i];
                        var dsp = FreeformWalls.DoorSpec(dt);
                        var dlbl = $"{Tx(dsp.GetString("name_tr", dt), dsp.GetString("name_en", dt))} · ${dsp.GetInt("cost", 20)}";
                        var dsel = FreeDoorType == dt;
                        var db = Btn("DoorType" + dt, dlbl, () =>
                        {
                            FreeDoorType = dt;
                            ClearDesign();
                            Refresh();
                        }, 10 + i * 248, pillY, 240, 30, false, tools);
                        MenuStyle071.ActionBtn(db, 240, 30, dsel, 12, "soft");
                        StyleGlassBuildButton(db, dsel);
                    }
                }
                else if (Tool == "floor_paint")
                {
                    var fids = FloorTiles.Ids();
                    var fPw = Mathf.Min(236, Mathf.FloorToInt(1210f / Mathf.Max(1, fids.Count)) - 6);
                    for (var i = 0; i < fids.Count; i++)
                    {
                        var fid = fids[i];
                        var fsp = FloorTiles.Spec(fid);
                        var flbl = $"{Tx(fsp.GetString("name_tr", fid), fsp.GetString("name_en", fid))} · ${fsp.GetInt("cost", 18)}";
                        var fsel = FloorType == fid;
                        var fb = Btn("FloorType" + fid, flbl, () =>
                        {
                            FloorType = fid;
                            ClearDesign();
                            Refresh();
                        }, 10 + i * (fPw + 6), pillY, fPw, 30, false, tools);
                        MenuStyle071.ActionBtn(fb, fPw, 30, fsel, 12, "soft");
                        StyleGlassBuildButton(fb, fsel);
                    }
                }

                var rotate = Btn("BuildRotate", "R", RotatePlacement, 946, rowY, 56, 36, false, tools);
                MenuStyle071.ActionBtn(rotate, 56, 36, false, 13, "soft", "rotate");
                StyleGlassBuildButton(rotate, false);
                rotate.interactable = true;

                var cancel = Btn("BuildCancel", Tx("İptal", "Cancel"), () => { ClearDesign(); Refresh(); }, 1008, rowY, 96, 36, false, tools);
                MenuStyle071.ActionBtn(cancel, 96, 36, false, 13, "soft");
                StyleGlassBuildButton(cancel, false);

                var confirm = Btn("BuildConfirm", Tx("Onayla", "Confirm"), ConfirmLayout, 1110, rowY, 116, 36, false, tools);
                MenuStyle071.ActionBtn(confirm, 116, 36, true);
                StyleGlassBuildButton(confirm, true);
                confirm.interactable = Candidate.Count > 0 && Pinned && PlacementReason() == "";
            }

            var ctxRow = Put("", 14, bottomY, 1208, 18, 12, MenuStyle071.Muted, tools);
            ctxRow.overflowMode = TextOverflowModes.Ellipsis;
            ctxRow.name = "BuildContext";
            UpdateStudioContext();

            if (StyleOpen)
            {
                StylePanel.Draw(this);
            }
            else if (Tool == "select" && items.ContainsKey(SelectedItem))
            {
                var mb = Btn("MoveObject", Tx("Taşı", "Move"), MoveItem, 10, pillY, 120, 30, false, tools);
                MenuStyle071.ActionBtn(mb, 120, 30, false, 12, "soft");
                StyleGlassBuildButton(mb, false);
                if (!StudioLayout.Owned(SelectedItem))
                {
                    var rb = Btn("RemoveObject", Tx("Kaldır", "Remove"), RemoveItem, 136, pillY, 120, 30, false, tools);
                    MenuStyle071.ActionBtn(rb, 120, 30, false, 12, "soft");
                    StyleGlassBuildButton(rb, false);
                    var sb = Btn("StoreSelected", Tx("Depoya al", "Store item"), QueueStore, 262, pillY, 150, 30, false, tools);
                    MenuStyle071.ActionBtn(sb, 150, 30, false, 12, "soft");
                    StyleGlassBuildButton(sb, false);
                }
                Station.Selection(this);
            }
            else if (Tool == "select" && !string.IsNullOrEmpty(SelectedRoom) && StudioLayout.RoomById(d, SelectedRoom).Count > 0)
            {
                var rzb = Btn("ResizeRoomBtn", Tx("Odayı yeniden çiz", "Resize room"), StartResizeRoom, 10, pillY, 180, 30, false, tools);
                MenuStyle071.ActionBtn(rzb, 180, 30, false, 12, "soft");
                StyleGlassBuildButton(rzb, false);
                var rmb = Btn("RemoveRoomBtn", Tx("Odayı kaldır", "Remove room"), QueueRemoveRoom, 196, pillY, 156, 30, false, tools);
                MenuStyle071.ActionBtn(rmb, 156, 30, false, 12, "soft");
                StyleGlassBuildButton(rmb, false);
                var rdb = Btn("RotateRoomDoorBtn", Tx("Kapıyı çevir [R]", "Rotate door [R]"), RotateSelectedRoomDoor, 358, pillY, 176, 30, false, tools);
                MenuStyle071.ActionBtn(rdb, 176, 30, false, 12, "soft", "rotate");
                StyleGlassBuildButton(rdb, false);
            }
        }

        /// <summary>Items sold in three looks that differ in design only.</summary>
        public static bool HasDesigns(string kind) => kind == "painting" || kind == "rug";

        public string DesignName(string kind, int tier) => kind == "painting"
            ? tier == 0 ? Tx("Dağ manzarası", "Mountains") : tier == 1 ? Tx("Kemerler", "Arches") : Tx("Soyut", "Abstract")
            : tier == 0 ? Tx("Mavi", "Blue") : tier == 1 ? Tx("Çizgili", "Striped") : Tx("Yuvarlak", "Round");

        public void PickModel(int i)
        {
            Tier = i;
            ClearDesign();
            Refresh();
        }

        public void UpdateStudioContext(string reason = "?")
        {
            if (Paper == null) return;
            var palette = Paper.Find("BuildPalette");
            var row = palette != null ? palette.Find("BuildContext")?.GetComponent<TextMeshProUGUI>() : null;
            var confirmBtn = palette != null ? palette.Find("BuildConfirm")?.GetComponent<Button>() : null;
            var why = reason == "?" ? PlacementReason() : reason;
            if (confirmBtn != null) confirmBtn.interactable = Candidate.Count > 0 && Pinned && why == "";

            var d = Data();
            var items = d.GetDict("items");
            var roomCfg = StudioLayout.C.GetDict("room");
            var hint = IsRoomTool()
                ? (FmtD(Tx("İki köşe seç veya sürükle · En az %d × %d · Duvar $%d/kenar · Kapı $%d", "Select two corners or drag · Min %d × %d · Wall $%d/edge · Door $%d"),
                    roomCfg.GetInt("min", 3), roomCfg.GetInt("min", 3), roomCfg.GetInt("wall", 11), roomCfg.GetInt("door", 36))
                    + "  ·  " + string.Format(Tx("Kapı: {0} · R: Kapı yönü", "Door: {0} · R: Door side"), DoorSideLabel(RoomDoorSide)))
                : Tx("Sol Tık: Yerleştir · R: Döndür · Sağ Tık: İptal · Ctrl+Z: Geri al", "Left Click: Place · R: Rotate · Right Click: Cancel · Ctrl+Z: Undo");

            if (Tool == "free_wall" || Tool == "box_room")
            {
                var fwSpec = FreeformWalls.WallSpec(FreeWallType);
                var wk = Tx(fwSpec.GetString("name_tr", "Standart Ofis Duvarı"), fwSpec.GetString("name_en", "Standard Wall"));
                var sPct = Mathf.RoundToInt((float)fwSpec.GetDouble("sound_insulation", 0.25) * 100f);
                var tPct = Mathf.RoundToInt((float)fwSpec.GetDouble("thermal_insulation", 0.20) * 100f);
                var pr = fwSpec.GetInt("prestige", 0);
                var wcost = fwSpec.GetInt("cost", 25);
                hint = Tool == "box_room"
                    ? string.Format(Tx("{0} · ${1}/duvar · Sürükle: Dikdörtgen Oda Çiz · R: Duvar Tipi", "{0} · ${1}/wall · Drag: Box Room · R: Cycle Wall"), wk, wcost)
                    : string.Format(Tx("{0} · ${1} · Ses %{2} · Isı %{3} · Prestij +{4} · R: Değiştir", "{0} · ${1} · Sound {2}% · Thermal {3}% · Prestige +{4} · R: Cycle"), wk, wcost, sPct, tPct, pr);
                if (AreaRent.IsEmptyLot(d))
                {
                    var am = AreaRent.Metrics(d, typeof(StudioLayout));
                    var tm2 = am.GetInt("total_m2", 0);
                    if (tm2 == 0)
                        hint += "  |  " + Tx("İlk odanı kapatmak için duvar çiz · $2/m²/ay", "Draw walls to enclose your first room · $2/m²/mo");
                    else
                        hint += "  |  " + FmtD(Tx("Alan: %d m² · Kira: $%d/ay", "Area: %d m² · Rent: $%d/mo"), tm2, am.GetInt("monthly_rent", 0));
                }
            }
            else if (Tool == "free_door")
            {
                var dspec = FreeformWalls.DoorSpec(FreeDoorType);
                var dname = Tx(dspec.GetString("name_tr", "Standart Ahşap Kapı"), dspec.GetString("name_en", "Wood Door"));
                var dsPct = Mathf.RoundToInt((float)dspec.GetDouble("sound_insulation", 0.25) * 100f);
                var dtPct = Mathf.RoundToInt((float)dspec.GetDouble("thermal_insulation", 0.20) * 100f);
                var dpr = dspec.GetInt("prestige", 0);
                hint = string.Format(Tx("{0} · ${1} · Ses %{2} · Isı %{3} · Prestij +{4} · R: Değiştir", "{0} · ${1} · Sound {2}% · Thermal {3}% · Prestige +{4} · R: Cycle"),
                    dname, dspec.GetInt("cost", 20), dsPct, dtPct, dpr);
            }
            else if (Tool == "free_window")
            {
                hint = Tx("Duvara tıkla: pencere açılır, tekrar tıkla: kapanır · Yan yana pencereler birleşir · Gündüz odadakilere konfor ve hız katar · R: Genişlik",
                    "Click a wall to open a window, click again to close it · Neighbours merge · Daylight adds comfort and speed in the room · R: Width");
            }
            else if (Tool == "bulldoze")
            {
                hint = Tx("Tıkla veya sürükle: duvar, zemin ve eşya seç · Tekrar tıkla: çıkar · Del: Sil · Esc: Temizle", "Click or drag: select walls, floors & items · Click again: deselect · Del: Delete · Esc: Clear");
            }
            else if (Tool == "free_erase")
            {
                hint = Tx("Tıkla veya sürükle: duvarları yık · $0", "Click or drag: erase walls · $0");
            }
            else if (Tool == "floor_paint")
            {
                var flSp = FloorTiles.Spec(FloorType);
                var flName = Tx(flSp.GetString("name_tr", "Ahşap Parke"), flSp.GetString("name_en", "Wood Flooring"));
                var bonuses = new List<string>();
                if (flSp.GetInt("comfort", 0) > 0) bonuses.Add(FmtD(Tx("Konfor +%d", "Comfort +%d"), flSp.GetInt("comfort", 0)));
                if (flSp.GetInt("prestige", 0) > 0) bonuses.Add(FmtD(Tx("Prestij +%d", "Prestige +%d"), flSp.GetInt("prestige", 0)));
                if (flSp.GetDouble("noise_absorb", 0.0) > 0.0) bonuses.Add(FmtD(Tx("Ses -%d%", "Noise -%d%%"), Mathf.RoundToInt((float)flSp.GetDouble("noise_absorb", 0.0) * 100f)));
                if (flSp.GetDouble("heat_mod", 0.0) < 0.0) bonuses.Add(FmtD(Tx("Isı %d%", "Heat %d%%"), Mathf.RoundToInt((float)flSp.GetDouble("heat_mod", 0.0) * 100f)));
                if (flSp.GetDouble("walk_mult", 1.0) > 1.0) bonuses.Add(FmtD(Tx("Hız +%d%", "Speed +%d%%"), Mathf.RoundToInt(((float)flSp.GetDouble("walk_mult", 1.0) - 1f) * 100f)));
                var btxt = bonuses.Count > 0 ? string.Join(" · ", bonuses) : Tx("Standart", "Standard");
                hint = string.Format(Tx("{0} · ${1}/m² · {2} · Sürükle-döşe · R: Değiştir", "{0} · ${1}/m² · {2} · Drag to lay · R: Cycle"), flName, flSp.GetInt("cost", 18), btxt);
            }
            else if (Tool == "floor_erase")
            {
                hint = Tx("Sürükle: zemini kaldır · Maliyetin %50'si iade edilir", "Drag: remove floor · 50% cost refunded");
            }

            if (Tool == "station")
                hint = $"{WorkstationMenu.Names[Station.Preset]}  ×{StudioLayout.Rate("desk", Station.Desk) * StudioLayout.Rate("pc", Station.Pc):F2}  ·  " + Tx("Parçaya tıkla, özelleştir veya yer seç.", "Click a part to customize or choose a tile.");
            if (Tool == "parts")
                hint = Tx("İstasyon parçası veya zemin bitkisi seç.", "Choose a workstation attachment or a floor plant.");
            if (StudioLayout.MountedKind(Tool))
                hint = ProductName(Tool) + "  ·  " + Tx("Bir masaya tıkla, sonra onayla.", "Click a desk, then confirm.");
            if (Tool == "plant")
                hint = Tx("Yakın masalara konfor sağlayacak boş bir karo seç.", "Choose a free tile near the desks you want to improve.");
            if (Tool == "painting")
                hint = Tx("Duvara tıkla; altına koltuk veya masa konabilir. Yakındaki masalara konfor katar. R: duvar değiştir.", "Click a wall; a sofa or desk fits below. Adds comfort to nearby desks. R: change wall.");
            if (Tool == "rug")
                hint = Tx("Zemine serilir; üstüne eşya konur ve üzerinde yürünür. Yakındaki masalara konfor katar.", "Lies on the floor; items stand on it and people walk over it. Adds comfort to nearby desks.");
            if (Tool == "bookshelf")
                hint = Tx("Arkasını duvara ver. Yakındaki masalara konfor katar.", "Put its back to a wall. Adds comfort to nearby desks.");
            if (Tool == "floor_lamp")
                hint = Tx("Masaların yakınına koy: akşam çevresindeki herkes daha verimli olur.", "Place it near desks: everyone around it works better in the evening.");
            if (Tool == "wall_lamp")
                hint = Tx("Duvar dibindeki bir kareye tıkla; altındaki zemin boş kalır. R: duvar değiştir.", "Click a tile beside a wall; the floor below stays free. R: change wall.");
            if (Tool == "ac" && Tier == 0)
                hint = Tx("Duvar dibindeki bir kareye tıkla: klima duvara asılır, altı boş kalır. R: duvar değiştir.", "Click a tile beside a wall: the AC hangs on it, the floor below stays free. R: change wall.");
            if (StudioNavigation.SocialKind(Tool) || Tool == "ops_kiosk")
                hint = Quick.PlacementTip(this, Tool);
            if (StudioLayout.C.GetDict("assets").ContainsKey(Tool))
            {
                var eqHintBadge = EquipmentRules.ItemBadgeTr(Tool, (Tool == "desk" || Tool == "pc" || Tool == "rack" || Tool == "ac") ? Tier : 0);
                if (!string.IsNullOrEmpty(eqHintBadge))
                    hint = DisplayText.L(eqHintBadge) + (string.IsNullOrEmpty(hint) ? "" : "   ·   " + hint);
            }
            if (Tool == "select")
                hint = Tx("Eşya veya oda seç, sürükle/düzenle ve onayla. Taşıma ücretsiz.", "Select an item or room to drag/edit and confirm. Moving is free.");
            if (Tool == "select" && items.ContainsKey(SelectedItem))
            {
                hint = ProductName(items.GetDict(SelectedItem).GetString("kind", "")) + "   ·   " + hint;
            }
            else if (Tool == "select" && !string.IsNullOrEmpty(SelectedRoom))
            {
                var selRm = StudioLayout.RoomById(d, SelectedRoom);
                if (selRm.Count > 0)
                {
                    var rr = selRm.GetList("rect");
                    var rlabel = selRm.GetString("kind", "") == "office" ? Tx("Ofis Odası", "Office Room") : Tx("Sistem Odası", "Server Room");
                    hint = $"{rlabel} {rr[2]} × {rr[3]}   ·   {string.Format(Tx("Kapı: {0}", "Door: {0}"), DoorSideLabel(StudioLayout.RoomDoorSide(selRm)))}   ·   {Tx("Yeniden çiz veya kaldır", "Resize or remove")}";
                }
            }

            if (Candidate.Count > 0)
            {
                var cop = Candidate.GetString("op", "");
                var isRmOp = cop == "room" || cop == "add_room" || cop == "resize_room" || cop == "remove_room";
                var name = cop == "put" ? ProductName(Candidate.GetString("kind", "")) : Tx("Yerleşim", "Layout");
                if (cop == "room")
                {
                    var r = Candidate.GetList("rect");
                    name = $"{Tx("Sistem Odası", "Server Room")} {r[2]} × {r[3]}";
                }
                else if (cop == "add_room")
                {
                    var r = Candidate.GetList("rect");
                    name = $"{(Candidate.GetString("kind", "") == "office" ? Tx("Ofis Odası", "Office Room") : Tx("Sistem Odası", "Server Room"))} {r[2]} × {r[3]}";
                }
                else if (cop == "resize_room")
                {
                    var crm = StudioLayout.RoomById(d, Candidate.GetString("id", ""));
                    var r = Candidate.GetList("rect");
                    name = $"{(crm.GetString("kind", "") == "office" ? Tx("Ofis Odası", "Office Room") : Tx("Sistem Odası", "Server Room"))} {r[2]} × {r[3]}";
                }
                else if (cop == "remove_room")
                {
                    var crm = StudioLayout.RoomById(d, Candidate.GetString("id", ""));
                    name = Tx("Odayı kaldır", "Remove room") + ": " + (crm.GetString("kind", "") == "office" ? Tx("Ofis Odası", "Office Room") : Tx("Sistem Odası", "Server Room"));
                }
                else if (cop == "add_wall")
                {
                    var ctype = Candidate.GetString("type", "");
                    if (!string.IsNullOrEmpty(ctype))
                    {
                        var cspec = FreeformWalls.WallSpec(ctype);
                        name = Tx(cspec.GetString("name_tr", "Standart Ofis Duvarı"), cspec.GetString("name_en", "Standard Wall"));
                    }
                    else
                    {
                        name = Candidate.GetString("kind", "server") == "office" ? Tx("Ofis Duvarı", "Office Wall") : Tx("Sistem Duvarı", "Server Wall");
                    }
                }
                else if (cop == "add_walls")
                {
                    var wCnt = Candidate.GetList("edges").Count;
                    var ctypeB = Candidate.GetString("type", "");
                    var wlabel = Tx("duvar", "walls");
                    if (!string.IsNullOrEmpty(ctypeB))
                    {
                        var cspecB = FreeformWalls.WallSpec(ctypeB);
                        name = $"{wCnt} {wlabel} ({Tx(cspecB.GetString("name_tr", "Duvar"), cspecB.GetString("name_en", "Wall"))})";
                    }
                    else
                    {
                        name = $"{wCnt} {wlabel}";
                    }
                }
                else if (cop == "set_wall_door")
                {
                    if (Candidate.GetBool("door", false))
                    {
                        var cdt = Candidate.GetString("door_type", "");
                        if (!string.IsNullOrEmpty(cdt))
                        {
                            var cdsp = FreeformWalls.DoorSpec(cdt);
                            name = Tx(cdsp.GetString("name_tr", "Kapı Ekle"), cdsp.GetString("name_en", "Place Door"));
                        }
                        else name = Tx("Kapı Ekle", "Place Door");
                    }
                    else name = Tx("Kapı Kaldır", "Remove Door");
                }
                else if (cop == "set_wall_window")
                {
                    name = Candidate.GetBool("window", false) ? Tx("Pencere Ekle", "Add Window") : Tx("Pencere Kaldır", "Remove Window");
                }
                else if (cop == "remove_wall")
                {
                    name = Tx("Duvar Yık", "Erase Wall");
                }
                else if (cop == "remove_walls")
                {
                    name = $"{Tx("Duvar Yık", "Erase Walls")} · {Candidate.GetList("edges").Count} {Tx("duvar", "walls")}";
                }
                else if (cop == "set_floors" || cop == "remove_floors")
                {
                    var fcs = Candidate.GetList("cells");
                    var fw = 1;
                    var fh = 1;
                    if (fcs.Count > 0 && fcs[0] is List<object> firstCell && firstCell.Count >= 2)
                    {
                        var minX = Convert.ToInt32(firstCell[0]);
                        var maxX = minX;
                        var minY = Convert.ToInt32(firstCell[1]);
                        var maxY = minY;
                        foreach (var rawFc in fcs)
                        {
                            if (rawFc is not List<object> fc || fc.Count < 2) continue;
                            var fx = Convert.ToInt32(fc[0]);
                            var fy = Convert.ToInt32(fc[1]);
                            minX = Math.Min(minX, fx); maxX = Math.Max(maxX, fx);
                            minY = Math.Min(minY, fy); maxY = Math.Max(maxY, fy);
                        }
                        fw = maxX - minX + 1;
                        fh = maxY - minY + 1;
                    }
                    if (cop == "set_floors")
                    {
                        var fsp = FloorTiles.Spec(Candidate.GetString("floor", "wood"));
                        name = $"{Tx(fsp.GetString("name_tr", "Zemin"), fsp.GetString("name_en", "Floor"))} {fw}×{fh}";
                    }
                    else
                    {
                        name = $"{Tx("Zemin Sil", "Erase Floor")} · {fcs.Count} m²";
                    }
                }

                if (Candidate.ContainsKey("pc_tier"))
                    name = $"{WorkstationMenu.Names[Station.Preset]}  ×{StudioLayout.Rate("desk", Station.Desk) * StudioLayout.Rate("pc", Station.Pc):F2}";

                var cost = (isRmOp || cop == "add_wall" || cop == "add_walls" || cop == "set_wall_door" || cop == "set_wall_window"
                    || cop == "remove_wall" || cop == "remove_walls" || cop == "set_floors" || cop == "remove_floors"
                    || (why != "bounds" && why != "unknown"))
                    ? StudioLayout.Amount(d, Candidate)
                    : 0;
                var status = why != "" ? TextReason(why) : Tx("Onay bekliyor", "Awaiting confirmation");
                if ((cop == "room" || cop == "add_room" || cop == "resize_room") && !Pinned && why == "")
                    status = Tx("İkinci köşeyi seç veya sürüklemeyi bitir", "Choose the second corner or release the drag");

                hint = ((cop == "remove_floors" || cop == "set_wall_window") && cost < 0)
                    ? $"{name}   ·   {FmtD(Tx("İade +$%d", "Refund +$%d"), -cost)}   ·   {status}"
                    : $"{name}   ·   ${cost}   ·   {status}";

                if (cop == "add_walls" && Tool == "box_room" && BoxRoomDims.x > 0 && BoxRoomDims.y > 0)
                {
                    var bm2 = BoxRoomDims.x * BoxRoomDims.y;
                    var brent = bm2 * AreaRent.RatePerM2;
                    var bstatus = why != "" ? TextReason(why) : Tx("Bırak: Yerleştir", "Release: Place");
                    hint = $"{BoxRoomDims.x}×{BoxRoomDims.y} · {bm2} m² · ${cost} + ${brent}/{Tx("ay", "mo")}   ·   {bstatus}";
                }
                if (cop == "add_wall" && AreaRent.IsEmptyLot(d) && Candidate.ContainsKey("type"))
                {
                    var pv = AreaRent.PreviewAfterWall(d, typeof(StudioLayout), Candidate.GetString("edge", ""), Candidate.GetString("type", ""));
                    var ad = pv.GetInt("area_delta", 0);
                    var md = pv.GetInt("monthly_delta", 0);
                    var deltaStr = ad > 0 ? $" (+{ad} m², +${md}/{Tx("ay", "mo")})" : (ad < 0 ? $" ({ad} m², {md}/{Tx("ay", "mo")})" : "");
                    hint += $"  |  {pv.GetInt("total_m2", 0)} m² · ${pv.GetInt("monthly_rent", 0)}/{Tx("ay", "mo")}{deltaStr}";
                }
            }

            if (Tool == "copy_bp")
                hint = Tx("Kopyalanacak oda/istasyon/rack alanını sürükle", "Drag over a room/station/rack area to copy");
            else if (Tool == "place_bp")
            {
                hint = Tx("Blueprint yapıştır · R: döndür · Tıkla/Enter: yerleştir", "Paste blueprint · R: rotate · Click/Enter: place");
                if (AreaReport.Count > 0)
                {
                    var count = AreaReport.GetInt("count", 0);
                    var usable = 0;
                    foreach (var rawLoc in AreaReport.GetList("candidates"))
                        if (rawLoc is Dictionary<string, object> loc && loc.GetString("reason", "") == "") usable++;
                    hint = FmtD(Tx("%d öğe  ·  Toplam $%d  ·  Kasa $%d  ·  Geçerli %d/%d", "%d items  ·  Total $%d  ·  Cash $%d  ·  Valid %d/%d"),
                        count, AreaReport.GetInt("total", 0), Sim.Cash, usable, count);
                    hint += "   |   " + (why != "" ? TextReason(why) : Tx("Erişim açık", "Access clear"));
                }
            }
            else if (Tool == "area")
            {
                hint = Tx("Alanı sürükle · R: döndür · Enter: tümünü yerleştir", "Drag an area · R: rotate · Enter: place all");
                if (AreaReport.Count > 0)
                {
                    var count = AreaReport.GetInt("count", 0);
                    var usable = 0;
                    foreach (var rawLoc in AreaReport.GetList("candidates"))
                        if (rawLoc is Dictionary<string, object> loc && loc.GetString("reason", "") == "") usable++;
                    hint = FmtD(Tx("%d istasyon  ·  Toplam $%d  ·  Kasa $%d  ·  Geçerli %d/%d", "%d stations  ·  Total $%d  ·  Cash $%d  ·  Valid %d/%d"),
                        count, AreaReport.GetInt("total", 0), Sim.Cash, usable, count);
                    hint += "   |   " + (why != "" ? TextReason(why) : Tx("Erişim açık", "Access clear"));
                }
            }
            else if (Tool == "depot")
            {
                var dk = d.GetDict("depot").GetDict(DepotId).GetString("kind", "");
                hint = string.Format(Tx("Depodan: {0}  ·  Kurulum $0", "From storage: {0}  ·  Install $0"), ProductName(dk))
                    + "   |   " + (why != "" ? TextReason(why) : Tx("Hedefi seç ve onayla", "Select destination and confirm"));
                if (DepotUpgrade && why == "") hint += "   ·   " + Tx("Eski parça depoya döner", "Old part returns to storage");
            }
            if (Candidate.GetString("op", "") == "store")
                hint = Tx("Depoya kaldır  ·  Mülkiyet şirkette  ·  $0", "Store item  ·  Company retains ownership  ·  $0") + "   |   " + (why != "" ? TextReason(why) : Tx("Onay bekliyor", "Awaiting confirmation"));

            var sHint = StarterHint();
            var finalHint = (string.IsNullOrEmpty(StudioNote) || Candidate.Count > 0) ? hint : $"{hint}   ·   {StudioNote}";
            if (why != "") StudioNote = TextReason(why);
            if (row != null) row.text = !string.IsNullOrEmpty(sHint) ? $"{sHint}   |   {finalHint}" : finalHint;
        }

        public void BeginDepotPlacement(string id, bool upgrade = false)
        {
            if (!Data().GetDict("depot").ContainsKey(id)) return;
            if (Stage != "play") Nav("play");
            if (!Building) ToggleBuild();
            DepotId = id;
            DepotUpgrade = upgrade;
            RotationSlot = 0;
            SelectedItem = "";
            ChooseTool("depot");
        }

        private void FinishCopyBp()
        {
            if (Candidate.GetString("op", "") != "copy_bp") return;
            var bp = StationTemplates.CopyBlueprint(Data(), Candidate.GetList("from"), Candidate.GetList("to"));
            ClearDesign();
            if (bp.Count == 0)
            {
                StudioNote = Tx("Seçilen alanda kopyalanacak istasyon veya ekipman yok.", "No stations or equipment to copy in selected area.");
                Refresh();
                return;
            }
            BlueprintClip = bp;
            Tool = "place_bp";
            RotationSlot = 0;
            StudioNote = FmtD(Tx("%d öğe kopyalandı; yapıştırmak için tıkla, R ile döndür.", "%d items copied; click to place, R to rotate."), bp.GetList("entries").Count);
            Refresh();
        }

        public void BeginArea(string name = "")
        {
            AreaName = name;
            ChooseTool("area");
        }

        public string TextReason(string k)
        {
            switch (k)
            {
                case "slot_taken": return Tx("Bu saat ayrılmış; hibrit takvimden düzenle.", "This time is reserved; edit the shared calendar.");
                case "person_booked": return Tx("Çalışanın bu saatte başka bir masası var.", "This employee has another desk at that time.");
                case "hybrid_window": return Tx("Hafta içi sabah veya öğleden sonra seç.", "Choose a weekday morning or afternoon.");
                case "not_hired": return Tx("Önce ekipten bir çalışan seç.", "Choose a current employee.");
                case "template_name": return Tx("Şablon için geçerli bir ad gir.", "Enter a valid template name.");
                case "template_exists": return Tx("Bu ad kullanılıyor.", "This name is already in use.");
                case "template_missing": return Tx("Şablon bulunamadı.", "Template not found.");
                case "template_limit": return Tx("Şablon sınırı doldu; birini sil.", "Template limit reached; remove one first.");
                case "batch_limit": return Tx("Tek seferde daha küçük bir alan çiz.", "Draw a smaller area at a time.");
                case "tier_upgrade": return Tx("Daha yüksek seviyeli, uyumlu bir parça seç.", "Select a compatible higher-tier component.");
                case "cash": return Tx("Bakiye yetersiz; hiçbiri satın alınmaz.", "Insufficient cash; nothing is purchased.");
                case "owned_fixture": return Tx("Mevcut şirket eşyası: taşınabilir, tekrar satın alınamaz veya satılamaz.", "Company-owned item: movable, not for purchase or sale.");
                case "no_facility_route": return Tx("Cihazın servis yüzüne giden yol kapalı", "No clear route to the device’s service side");
                case "booked_station": return Tx("Masa bu dönem için ayrıldı; dönem kapanınca değiştir.", "This desk is booked; change it between periods.");
                case "plant_in_use": return Tx("Önce sunucuyu sabit tesise veya boş kabine taşı", "Return the server to the plant or another empty rack first");
                case "rack_filled": return Tx("Önce kabindeki sunucuları çıkar", "Take the servers out of the cabinet first");
                case "plant_busy": return Tx("Önce açık işletim kararını tamamla", "Finish the pending operations decision first");
                case "worker_here": return Tx("Burada çalışan var", "Employee in the way");
                case "unassign": return Tx("Önce personel atamasını kaldır", "Unassign the employee first");
                case "desk_reserve": return Tx("İlk çalışma masası ve PC için bütçe gerekli", "Keep enough cash for a desk and PC");
                case "product_reserve": return Tx("Ürün kurulumu için $180 ayrıldı", "$180 reserved for product setup");
                case "wage_reserve": return Tx("Günlük ücretler için para ayrıldı", "Daily payroll reserved");
                case "bounds": return Tx("Ofis inşa alanı dışında", "Outside the office build area");
                case "small": return Tx("En az 3 × 3 karo", "At least 3 × 3 tiles");
                case "studio_busy_book": return Tx("Bu sözleşme bitene kadar yeni harcama kapalı", "New build spending resumes after this guided contract");
                case "same": return Tx("Oda değişmedi", "Room unchanged");
                case "needs_desk": return Tx("Parçayı bağlamak için bir masa seç", "Select a desk to attach this component");
                case "detach_part": return Tx("Önce masaya bağlı parçaları taşı veya kaldır", "Move or remove the desk attachments first");
                case "occupied": return Tx("Alan dolu", "Space occupied");
                case "room_occupied": return Tx("Oda bir masayı veya ofis eşyasını kapsıyor; eşyayı taşı ya da sınırı değiştir.", "Room overlaps a desk or furnishing; move it or change the outline.");
                case "room_overlap": return Tx("Başka bir odayla çakışıyor", "Overlaps another room");
                case "needs_room": return Tx("Önce kapılı teknik oda", "Build a server room first");
                case "wall_item": return Tx("Önce bu duvardaki klimayı veya apliği sök", "Take the AC or lamp off this wall first");
                case "needs_wall": return Tx("Duvara monte edilmeli", "Must be mounted on a wall");
                case "wall_cross": return Tx("Eşya duvarı kesiyor", "Wall crosses an item");
                case "doorway": return Tx("Kapının önü açık kalmalı", "Keep the doorway clear");
                case "detach_pc": return Tx("Önce masadaki PC'yi kaldır veya taşı", "Move or remove the PC first");
                case "no_door_route": return Tx("Koridordan kapıya yol kapalı", "No route from corridor to door");
                case "no_desk_route": return Tx("Masaya yürüyüş yolu kapalı", "No walkable approach to a desk");
                case "founder_here": return Tx("Kurucu alanda; önce dışarı çık", "Move the founder out of this space");
                default: return DisplayText.L(k);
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
                case "painting": return Tx("Tablo", "Painting");
                case "rug": return Tx("Halı", "Rug");
                case "bookshelf": return Tx("Kitaplık", "Bookshelf");
                case "kitchen": return Tx("Mutfak", "Kitchen");
                case "toilet": return Tx("Tuvalet", "Toilet");
                case "floor_lamp": return Tx("Ayaklı lamba", "Floor lamp");
                case "wall_lamp": return Tx("Duvar lambası", "Wall lamp");
                case "plant": return Tx("Bitki", "Plant");
                case "office_rack": return Tx("Ofis kabini", "Office cabinet");
                case "office_unit": return Tx("Ofis sunucusu", "Office server");
                case "office_cooler": return Tx("Ofis kliması", "Office cooler");
                case "annex_rack": return Tx("Ana sunucu kabini", "Primary host cabinet");
                case "annex_rack2": return Tx("İkinci sunucu kabini", "Second host cabinet");
                case "annex_cooler": return Tx("Tesis kliması", "Plant cooler");
                case "annex_extra": return Tx("Ek soğutma", "Extra cooling");
                case "decor_plant": return Tx("Saksı bitkisi", "Potted plant");
                case "decor_cabinet": return Tx("Ofis dolabı", "Office sideboard");
                case "decor_rug": return Tx("Ofis halısı", "Office rug");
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
