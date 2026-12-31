using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SaaSGame.Core.Office;

namespace SaaSGame.Core.Sim
{
    public class CoreHooks
    {
        private static readonly object _initLock = new object();
        public static bool Initialized { get; private set; }
#if UNITY_5_3_OR_NEWER
        private static bool _unityHooksInitialized;
#endif

        public static void EnsureInitialized()
        {
            if (Initialized)
            {
#if UNITY_5_3_OR_NEWER
                if (!_unityHooksInitialized) EnsureUnityHooks();
#endif
                return;
            }
            lock (_initLock)
            {
                if (Initialized)
                {
#if UNITY_5_3_OR_NEWER
                    if (!_unityHooksInitialized) EnsureUnityHooks();
#endif
                    return;
                }

            // Core/Office hooks
            StudioLayout.HiringValidId = Hiring.ValidId;

            LiveHardware.ClockCloseFor = OfficeClock.CloseFor;
            LiveHardware.ClockFounderStationFree = OfficeClock.FounderStationFree;
            LiveHardware.OperationsSite = s => new Shift(s).OperationsSite();
            LiveHardware.RackTelemetry = ModularRacks.RackTelemetry;
            LiveHardware.FeaturePoints = s => new Shift(s).FeaturePoints();
            // Deferred to Faz 5 (#10): scripts/office/office_crew.gd
            // LiveHardware.CrewProjectedTask stays at default.

            WorkstationConditions.OfficeShiftTimes = OfficeSchedule.ShiftTimes;
            WorkstationConditions.SimEmployees = s => new Shift(s).Employees();

            // Core/Sim hooks — OpenCompany
            OpenCompany.TeamShiftSettleReceipt = TeamShift.SettleReceipt;

            // VpsHosting
            VpsHosting.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // RivalDrama
            RivalDrama.TechAdoptedGen = TechEvolution.AdoptedGen;
            RivalDrama.SimEmployees = s => new Shift(s).Employees();
            RivalDrama.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);
            RivalDrama.SimResign = (s, id) => new Shift(s).Resign(id);

            // ModularRacks
            ModularRacks.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // ContractBoard
            ContractBoard.SimCountRole = (s, role) => new Shift(s).CountRole(role);
            ContractBoard.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // CompanyMilestones
            CompanyMilestones.ResilienceFailoverActive = ResilienceOps.FailoverActive;
            CompanyMilestones.ResilienceShieldActive = ResilienceOps.ShieldActive;
            CompanyMilestones.ResilienceNetworkActive = s => ResilienceOps.NetworkActive(s);
            CompanyMilestones.SimEmployees = s => new Shift(s).Employees();
            CompanyMilestones.SimWageBalance = s => new Shift(s).WageBalance();
            CompanyMilestones.SimLastSubscriptionReceipt = s => new Shift(s).LastSubscriptionReceipt();

            // BankLoans
            BankLoans.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // ResilienceOps
            ResilienceOps.SimEmployees = s => new Shift(s).Employees();
            ResilienceOps.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // ManagedServices
            ManagedServices.ResilienceRegionSlaQueue = ResilienceOps.RegionSlaQueue;
            ManagedServices.ResilienceRegionFault = ResilienceOps.RegionFault;
            ManagedServices.ResilienceFailoverActive = ResilienceOps.FailoverActive;
            ManagedServices.ModularRacksServiceHealth = ModularRacks.ServiceHealth;
            ManagedServices.PrepaidOnSlaBreach = (s, id, day) => PrepaidContracts.OnSlaBreach(s, id, day);
            ManagedServices.SimEmployees = s => new Shift(s).Employees();
            ManagedServices.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // ProductPortfolio
            ProductPortfolio.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);
            ProductPortfolio.SimRetargetFeatureWork = (s, oldId, newId) => new Shift(s).RetargetFeatureWork(oldId, newId);

            // CloudDatacenter
            CloudDatacenter.ModularRacksValidCatalog = ModularRacks.ValidCatalog;
            CloudDatacenter.ModularRacksGenMults = ModularRacks.RackGenMultipliers;
            CloudDatacenter.TechHardwareGenForRack = (book, rev) => TechEvolution.HardwareGenForRack(book, rev);
            CloudDatacenter.TechHeatMultForGen = TechEvolution.HeatMultiplierForGen;
            CloudDatacenter.TechPowerMultForGen = TechEvolution.PowerMultiplierForGen;
            CloudDatacenter.ProductPortfolioLoadUnits = ProductPortfolio.LoadUnits;
            CloudDatacenter.ProductPortfolioHeatUnits = s => ProductPortfolio.HeatUnits(s);
            CloudDatacenter.VpsLoadUnits = VpsHosting.LoadUnits;
            CloudDatacenter.VpsHeatUnits = s => VpsHosting.HeatUnits(s);
            CloudDatacenter.CrisisHeatwaveAmbientOffset = CrisisDirector.HeatwaveAmbientOffset;
            CloudDatacenter.SimEmployees = s => new Shift(s).Employees();
            CloudDatacenter.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // SaveSlots
            SaveSlots.ChapterLoadInto = ChapterSave.LoadInto;

            // RecoveryOps
            RecoveryOps.VirtualLabVector = (id, kind) => VirtualLab.Vector(id, kind?.ToString() ?? "");

            // SaasSubscribers
            SaasSubscribers.ModularRacksIsActive = ModularRacks.IsActive;
            SaasSubscribers.ModularRacksAffectedServices = s => ModularRacks.AffectedServices(s).Cast<object>().ToList();
            SaasSubscribers.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // InsolvencyTracker
            InsolvencyTracker.SimEmployees = s => new Shift(s).Employees();
            InsolvencyTracker.SimResign = (s, id) => new Shift(s).Resign(id);

            // MarketingSales
            MarketingSales.DramaLive = RivalDrama.Live;
            MarketingSales.DramaSnapshot = RivalDrama.Snapshot;
            MarketingSales.DramaWindow = RivalDrama.Window;
            MarketingSales.DramaRival = RivalDrama.Rival;
            MarketingSales.ResilienceFailoverActive = ResilienceOps.FailoverActive;
            MarketingSales.SimEmployees = s => new Shift(s).Employees();
            MarketingSales.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // TechEvolution
            TechEvolution.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // AnnualReport
            AnnualReport.IncomeKeys = FinanceSummary.Income;
            AnnualReport.CostKeys = FinanceSummary.Costs;
            AnnualReport.FinanceDayTotals = FinanceSummary.DayTotals;
            AnnualReport.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // OpenCompanyReplay
            OpenCompanyReplay.TeamReleasePerson = TeamShift.ReleasePerson;
            OpenCompanyReplay.TeamBegin = TeamShift.Begin;
            OpenCompanyReplay.TeamAdvanceLayout = (layout, raw, v) => TeamShift.AdvanceLayout(layout, raw, v);
            OpenCompanyReplay.TeamBusyPeople = TeamShift.BusyPeople;
            OpenCompanyReplay.TeamApplyLive = TeamShift.ApplyLive;

            // ProductJourney
            ProductJourney.SimEmployees = s => new Shift(s).Employees();
            ProductJourney.SimWageBalance = s => new Shift(s).WageBalance();
            ProductJourney.SimHasSubscriptionExtension = s => new Shift(s).HasSubscriptionExtension();

            // ChapterSave
            ChapterSave.MilestonesValid = CompanyMilestones.ValidSave;
            ChapterSave.ScenarioValid = StartingScenarios.Valid;
            ChapterSave.CompanyEventsValid = (book, state) => CompanyEvents.ValidSave(book as Dictionary<string, object>, state);
            ChapterSave.FinanceSummaryValid = FinanceSummary.Valid;
            ChapterSave.ProductStudioValid = ProductStudio.ValidSave;
            ChapterSave.VpsHostingValid = VpsHosting.ValidSave;
            ChapterSave.PrepaidContractsValid = PrepaidContracts.ValidSave;
            ChapterSave.ModularRacksValid = ModularRacks.ValidSave;
            ChapterSave.TechEvolutionValid = TechEvolution.ValidSave;
            ChapterSave.GrowthHistoryValid = GrowthHistory.ValidSave;
            // Deferred to Faz 5 (#10): scripts/office/office_style.gd
            // ChapterSave.OfficeStyleValid stays at default.
            ChapterSave.CrisisDirectorValid = CrisisDirector.ValidSave;
            ChapterSave.InsolvencyValid = InsolvencyTracker.ValidSave;
            ChapterSave.ContractBoardAudit = log => ContractBoard.Audit(log);
            ChapterSave.ContractBoardValidInvoice = ContractBoard.ValidInvoice;
            // Deferred to Faz 6A: scripts/ui/founder_setup.gd
            // ChapterSave.FounderSetupValid stays at default.
            ChapterSave.InventoryValidMeter = CompanyInventory.ValidMeter;
            ChapterSave.StaffHistoryBooks = s =>
            {
                var history = StaffHistory.History(s);
                return history?.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value);
            };
            ChapterSave.StaffHistoryValidBuilds = StaffHistory.ValidBuilds;
            ChapterSave.StaffHistoryValidBridge = (bridge, s) => StaffHistory.ValidBridge(bridge, s);
            ChapterSave.StaffHistoryBuildCost = StaffHistory.BuildCost;
            ChapterSave.SubscribersValidSave = (book, state) => SaasSubscribers.ValidSave(book as Dictionary<string, object>, state);
            ChapterSave.SubscribersHasExtension = book => SaasSubscribers.HasExtension(book as Dictionary<string, object>);
            ChapterSave.OfficeClockValid = (d, s) => OfficeClock.Valid(d as Dictionary<string, object>, s);
            // Deferred to Faz 5 (#10): scripts/office/office_crew.gd
            // ChapterSave.OfficeCrewValid stays at default.
            ChapterSave.OpenCompanyReplayValid = OpenCompanyReplay.Valid;
            ChapterSave.OpenCompanyViewSite = OpenCompany.ViewSite;
            ChapterSave.HostRoomValid = (raw, g, m, start, cash) =>
                HostRoom.Valid(raw as Dictionary<string, object>, g as Dictionary<string, object>, m as Dictionary<string, object>, start, cash);
            ChapterSave.TeamShiftValid = s =>
            {
                var hosts = s.GetDict("hosts");
                var goal = s.GetDict("goal");
                var migration = s.GetDict("migration");
                bool sys = s.GetBool("role", false);
                bool dev = s.GetInt("staff", 0) > 0;
                int start = s.GetInt("day", 1);
                int cash = s.GetInt("cash", 0);
                bool legacyDb = s.GetBool("managed_db", false);
                var members = new Shift(s).Employees();
                return TeamShift.Valid(s.GetDict("team"), hosts, goal, migration, sys, dev, start, cash, legacyDb, members, s.GetDict("studio"));
            };

            // CrisisDirector
            CrisisDirector.ResilienceShieldActive = ResilienceOps.ShieldActive;
            CrisisDirector.SimEmployees = s => new Shift(s).Employees();
            CrisisDirector.SimDismiss = (s, id) => new Shift(s).Dismiss(id);
            CrisisDirector.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // StartingScenarios
            StartingScenarios.SimEnsureLayoutScope = s => new Shift(s).EnsureLayoutScope();
            StartingScenarios.SimRecruit = (s, key, option) => new Shift(s).Recruit(key, option);
            StartingScenarios.SimStudioAction = (s, order) => new Shift(s).StudioAction(order);
            StartingScenarios.SimEmployees = s => new Shift(s).Employees();
            StartingScenarios.SimOfferFee = (_, sel) => sel >= 0 && sel < Shift.Offers.Count ? Shift.Offers[sel].GetInt("fee", 480) : 480;

            // PrepaidContracts
            PrepaidContracts.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // Shift — deferred to Faz 5 (#10): scripts/office/office_crew.gd
            // Shift.OfficeCrewVacantRecord stays at default.

            // ProductStudio
            ProductStudio.TechStudioMods = TechEvolution.StudioMods;
            ProductStudio.TechStudioModsForGen = TechEvolution.StudioModsForGen;
            ProductStudio.TechAdoptedGen = TechEvolution.AdoptedGen;
            ProductStudio.TechAdoptedGenFromDict = (book, track) => TechEvolution.AdoptedGenFromDict(book, track);
            ProductStudio.TechStudioDecayPenalty = TechEvolution.StudioDecayPenalty;
            ProductStudio.TechReleasedBy = TechEvolution.ReleasedBy;
            ProductStudio.TechGenIndex = TechEvolution.GenIndex;
            ProductStudio.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // CompanyEvents
            CompanyEvents.ResilienceEnrolled = ResilienceOps.Enrolled;
            CompanyEvents.ResilienceProcessDay = ResilienceOps.ProcessDay;
            CompanyEvents.ResilienceShieldActive = ResilienceOps.ShieldActive;
            CompanyEvents.ResilienceNetworkActive = ResilienceOps.NetworkActive;
            CompanyEvents.SimEmployees = s => new Shift(s).Employees();
            CompanyEvents.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // AnnualFairs
            AnnualFairs.SubscribersEnsure = SaasSubscribers.Ensure;
            AnnualFairs.SimEmployees = s => new Shift(s).Employees();
            AnnualFairs.SimCountRole = (s, role) => new Shift(s).CountRole(role);
            AnnualFairs.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // OfficeClock
            OfficeClock.ScenariosPending = StartingScenarios.Pending;
            OfficeClock.ScenariosEvaluate = (s, closing) => StartingScenarios.Evaluate(s, closing);
            OfficeClock.ResilienceProcessDay = s => ResilienceOps.ProcessDay(s);
            OfficeClock.ResilienceProcessRegion = s => ResilienceOps.ProcessRegion(s);
            OfficeClock.ResilienceFailoverActive = ResilienceOps.FailoverActive;
            OfficeClock.ProductStudioAdvanceDay = (s, day) => ProductStudio.AdvanceDay(s, day);
            OfficeClock.PortfolioSavedFeature = ProductPortfolio.SavedFeature;
            OfficeClock.ModularRacksAdvance = ModularRacks.Advance;
            OfficeClock.ModularRacksOutageMitigation = ModularRacks.OutageMitigation;
            OfficeClock.PrepaidCollectDue = s => PrepaidContracts.CollectDue(s);
            OfficeClock.ProductsPending = s =>
            {
                var p = ProductPortfolio.Pending(s);
                return p.IsEmpty() ? new List<object>() : new List<object> { p };
            };
            OfficeClock.ProductsCloseNight = ProductPortfolio.CloseNight;
            OfficeClock.ProductsOpenDay = ProductPortfolio.OpenDay;
            OfficeClock.CeoDayTick = CeoPolicies.DayTick;
            OfficeClock.CeoRecordLeaderPay = CeoPolicies.RecordLeaderPay;
            OfficeClock.CeoRunMaintenance = CeoPolicies.RunMaintenance;
            OfficeClock.CeoHasExpert = CeoPolicies.HasExpert;
            OfficeClock.CeoNightChoice = CeoPolicies.NightChoice;
            OfficeClock.CeoRecordNight = CeoPolicies.RecordNight;
            OfficeClock.SimEmployees = s => new Shift(s).Employees();
            OfficeClock.SimDailyWages = s => new Shift(s).DailyWages();
            OfficeClock.SimFeaturePoints = s => new Shift(s).FeaturePoints();
            OfficeClock.SimSelectedProduct = s => new Shift(s).SelectedProduct();
            OfficeClock.SimOfferHours = (_, sel) => sel >= 0 && sel < Shift.Offers.Count ? Shift.Offers[sel].GetInt("hours", 3) : 3;
            OfficeClock.SimOfferFee = (_, sel) => sel >= 0 && sel < Shift.Offers.Count ? Shift.Offers[sel].GetInt("fee", 480) : 480;
            OfficeClock.SimWork = (s, cm) => new Shift(s).Work(cm);
            OfficeClock.SimBranch = (s, own, cm) => new Shift(s).Branch(own, cm);
            OfficeClock.SimTeamWork = (s, kind) => new Shift(s).TeamWork(kind);
            OfficeClock.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);
            OfficeClock.SimHasOnCallSpecialist = s => new Shift(s).HasOnCallSpecialist();
            OfficeClock.SimContinueLiveSaasDay = (s, defer) => new Shift(s).ContinueLiveSaasDay(defer);
            OfficeClock.SimFinishTeamDayForHosting = s => new Shift(s).FinishTeamDayForHosting();
            OfficeClock.SimFinishTeamDay = s => new Shift(s).FinishTeamDay();
            OfficeClock.SimCloseCashDay = s => new Shift(s).CloseCashDay();
            OfficeClock.SimDispatch = (s, mode, fault) => new Shift(s).Dispatch(mode, fault);
            OfficeClock.SimRefreshLiveSaasLeads = s => new Shift(s).RefreshLiveSaasLeads();
            OfficeClock.SimResolveNight = s => new Shift(s).ResolveNight();

            // CeoPolicies
            CeoPolicies.SimEmployees = s => new Shift(s).Employees();
            CeoPolicies.MarketingOffered = MarketingSales.Offered;
            CeoPolicies.BookingAccept = SaasSubscribers.Accept;
            CeoPolicies.ProductAccept = (s, id, leadId) => ProductPortfolio.Accept(s, id, leadId).GetBool("ok", false);
            CeoPolicies.CloudSnapshot = CloudDatacenter.Snapshot;
            CeoPolicies.CloudPortfolioFree = CloudDatacenter.PortfolioFree;
            CeoPolicies.CloudDbCapacity = CloudDatacenter.DbCapacity;
            CeoPolicies.CloudRentAutomatic = CloudDatacenter.RentAutomatic;

            // FinanceSummary
            FinanceSummary.ResilienceSnapshot = ResilienceOps.Snapshot;
            FinanceSummary.PrepaidLiability = PrepaidContracts.Liability;
            FinanceSummary.PrepaidRefundDue = PrepaidContracts.RefundDue;
            FinanceSummary.SimDailyWages = s => new Shift(s).DailyWages();
            FinanceSummary.SimWageBalance = s => new Shift(s).WageBalance();

            // CalendarLedger
            CalendarLedger.ScenarioMonthly = StartingScenarios.Monthly;
            CalendarLedger.SimEmployees = s => new Shift(s).Employees();
            CalendarLedger.SimRecordCash = (s, k, amt) => new Shift(s).RecordCash(k, amt);

            // FounderGuide
            FounderGuide.SimEmployees = s => new Shift(s).Employees();

#if UNITY_5_3_OR_NEWER
                EnsureUnityHooks();
#endif

                Initialized = true;
            }
        }

#if UNITY_5_3_OR_NEWER
        private static void EnsureUnityHooks()
        {
            lock (_initLock)
            {
                if (_unityHooksInitialized) return;
                var targets = new (string typeName, string methodName)[]
                {
                    ("SaaSGame.Office.OfficeCrew", "RegisterCoreHooks"),
                    ("SaaSGame.Office.OfficeStyle", "RegisterCoreHooks"),
                    ("SaaSGame.UI.FounderSetup", "BindSaveValidator"),
                };
                int boundCount = 0;
                var assemblies = AppDomain.CurrentDomain.GetAssemblies();
                foreach (var (typeName, methodName) in targets)
                {
                    for (int i = 0; i < assemblies.Length; i++)
                    {
                        var type = assemblies[i].GetType(typeName, false);
                        if (type == null) continue;
                        var method = type.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
                        if (method != null)
                        {
                            try
                            {
                                method.Invoke(null, null);
                                boundCount++;
                            }
                            catch (Exception ex)
                            {
                                LogAdapter.Warn($"CoreHooks failed invoking {typeName}.{methodName}: {ex.Message}");
                            }
                        }
                        break;
                    }
                }
                if (boundCount == targets.Length)
                    _unityHooksInitialized = true;
            }
        }
#endif
    }
}
