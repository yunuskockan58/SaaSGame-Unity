using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace SaaSGame.UI
{
    /// <summary>
    /// Management shift overlay (0.7.2): server room camera, wall AC airflow/lamp signals,
    /// and management operations panel.
    /// </summary>
    public class Menu072 : Menu071
    {
        public GameObject Airflow;
        public GameObject SignalLamp;
        public Camera OpsCam;
        public bool CloseView = false;
        public float RibbonPhase = 0f;

        public override void OnReady()
        {
            base.OnReady();
        }

        public bool CanManage()
        {
            var continued = Sim.Continued;
            return ManagementShift.Eligible(Sim.Phase, Sim.OperatingGoal(), Sim.OperationsSite())
                && (continued.Count == 0 || continued.GetBool("transferred", false));
        }

        public override void CompanyPage()
        {
            base.CompanyPage();
            if (CanManage())
                Btn("Manage", Tx("Yönetici vardiyası", "Management shift"), OpenManagement, 41, 418, 215, 46, true);
        }

        public void OpenManagement()
        {
            if (!CanManage()) return;
            if (Sim.Management.Count == 0)
                Sim.Management = ManagementShift.Begin(Sim.OperatingGoal(), Sim.Role);
            Nav("management");
        }

        public override void Nav(string s)
        {
            if (Stage == "management" && s != "management" && OpsCam != null)
                OpsCam.enabled = false;
            base.Nav(s);
            if (s == "management") PositionOps();
        }

        public override void OnInput()
        {
            if (Stage == "management")
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    Section(0);
                    InputHandled = true;
                }
                else if (Input.GetKeyDown(KeyCode.V) && !IsInputFieldFocused())
                {
                    ToggleOps();
                    InputHandled = true;
                }
                return;
            }
            base.OnInput();
        }

        public void ToggleOps()
        {
            CloseView = !CloseView;
            PositionOps();
            Refresh();
        }

        public virtual void PositionOps()
        {
            if (OpsCam == null)
            {
                var go = new GameObject("OpsCamera");
                go.transform.SetParent(transform, false);
                OpsCam = go.AddComponent<Camera>();
                RenderLook.Grade(OpsCam);
                OpsCam.backgroundColor = MenuStyle071.Hex("#b7cbca");
                OpsCam.clearFlags = CameraClearFlags.SolidColor;
            }
            OpsCam.orthographic = !CloseView;
            OpsCam.orthographicSize = 3.8f;
            OpsCam.fieldOfView = 69f;
            OpsCam.transform.position = CloseView ? new Vector3(4.05f, 1.61f, 1.58f) : new Vector3(8.75f, 6.4f, 7.4f);
            OpsCam.transform.LookAt(CloseView ? new Vector3(5.06f, 1.15f, -2.1f) : new Vector3(4.35f, 0.72f, -0.95f));
            SetActiveCamera(OpsCam);
        }

        public void ActOps(string a)
        {
            if (!CanManage() || !Sim.ManagementAction(a)) return;
            Refresh();
        }

        public override void Render()
        {
            base.Render();
            if (Paper != null)
            {
                foreach (var label in Paper.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (label.text != null && label.text.EndsWith("0.7.1"))
                        label.text = label.text.Substring(0, label.text.Length - 5) + "0.7.2";
                }
            }
            if (Stage == "management" && Sim.Management.Count > 0) OpsPage();
            UpdateSignals();
        }

        public virtual void UpdateSignals()
        {
            if (Annex == null || Sim.Management.Count == 0)
            {
                if (Airflow != null) Airflow.SetActive(false);
                if (SignalLamp != null) SignalLamp.SetActive(false);
                return;
            }
            if (Airflow == null)
            {
                Airflow = NodeHelpers.CreateNode3D("Airflow", Annex.transform);
                var bladeColor = new Color(0.48f, 0.81f, 0.90f, 0.6f);
                var bladeMat = NodeHelpers.CreateStandardMaterial(bladeColor);
                bladeMat.hideFlags = HideFlags.HideAndDontSave;
                NodeHelpers.SetStandardTransparency(bladeMat, bladeColor);
                for (var i = 0; i < 3; i++)
                {
                    var blade = NodeHelpers.CreateBox($"Blade{i}", new Vector3(0.016f, 0.014f, 0.36f),
                        bladeColor, Airflow.transform);
                    var bCol = blade.GetComponent<Collider>();
                    if (bCol != null) NodeHelpers.SafeDestroy(bCol);
                    var bRend = blade.GetComponent<MeshRenderer>();
                    if (bRend != null) bRend.sharedMaterial = bladeMat;
                    blade.transform.localPosition = new Vector3(5.88f + i * 0.105f, 1.54f, -2.17f);
                    blade.transform.localEulerAngles = new Vector3(0.23f * Mathf.Rad2Deg, 0f, 0f);
                }
                SignalLamp = NodeHelpers.CreateBox("SignalLamp", new Vector3(0.11f, 0.075f, 0.055f), Color.white, Annex.transform);
                var sCol = SignalLamp.GetComponent<Collider>();
                if (sCol != null) NodeHelpers.SafeDestroy(sCol);
                var lampRend = SignalLamp.GetComponent<MeshRenderer>();
                if (lampRend != null)
                {
                    var lampMat = NodeHelpers.CreateStandardMaterial(Color.white);
                    lampMat.hideFlags = HideFlags.HideAndDontSave;
                    lampMat.EnableKeyword("_EMISSION");
                    lampRend.sharedMaterial = lampMat;
                }
                SignalLamp.transform.localPosition = new Vector3(6.2f, 1.65f, -2.19f);
            }
            var m = Sim.Management.GetString("mode", "normal");
            Airflow.SetActive(m == "normal" || m == "repaired");
            SignalLamp.SetActive(true);
            var r = SignalLamp.GetComponent<MeshRenderer>();
            if (r != null && r.sharedMaterial != null)
            {
                Color c;
                if (m == "fault") ColorUtility.TryParseHtmlString("#fb6c45", out c);
                else if (m == "off") ColorUtility.TryParseHtmlString("#535966", out c);
                else ColorUtility.TryParseHtmlString("#75d7d8", out c);
                r.sharedMaterial.color = c;
                r.sharedMaterial.EnableKeyword("_EMISSION");
                if (r.sharedMaterial.HasProperty("_EmissionColor")) r.sharedMaterial.SetColor("_EmissionColor", c);
            }
            SignalLamp.transform.localEulerAngles = new Vector3(0f, 0f, m == "fault" ? 0.78f * Mathf.Rad2Deg : 0f);
        }

        public override void OnTick(float delta)
        {
            base.OnTick(delta);
            if (Airflow != null && Airflow.activeSelf)
            {
                RibbonPhase = (RibbonPhase + delta * 2.2f) % (Mathf.PI * 2f);
                Airflow.transform.localPosition = new Vector3(0f, -0.014f * Mathf.Sin(RibbonPhase), 0.038f * Mathf.Sin(RibbonPhase));
            }
        }

        public virtual void OpsPage()
        {
            var s = Sim.Management;
            var p = MenuStyle071.Surface(Paper, 28, 26, 405, 640, new Color(0.07f, 0.15f, 0.19f, 0.95f));
            Put(Tx("OPERASYON  /  01", "OPERATIONS  /  01"), 19, 13, 360, 24, 14, MenuStyle071.Gold, p);
            Put(Tx("Sistem odası", "Server room"), 19, 39, 370, 49, 31, MenuStyle071.Ink, p);

            var mode = s.GetString("mode", "normal");
            var modeLabel = mode switch
            {
                "fault" => Tx("! Fan arızası", "! Fan fault"),
                "off" => Tx("Kapalı", "Off"),
                "repaired" => Tx("Onarıldı", "Repaired"),
                _ => Tx("Çalışıyor", "Running"),
            };
            Put($"{Tx("Duvar kliması", "Wall AC")}  ·  {modeLabel}", 19, 95, 370, 35, 21, MenuStyle071.Ink, p);
            var limit = ManagementShift.Cfg.GetInt("limit", 32);
            var hours = ManagementShift.Cfg.GetInt("hours", 8);
            var grace = ManagementShift.Cfg.GetInt("grace", 2);
            var credit = ManagementShift.Cfg.GetInt("credit", 0);
            Put($"{Tx("Oda", "Room")}   {s.GetInt("temp", 22)} °C    /    {limit} °C", 19, 135, 370, 33, 19, MenuStyle071.Lime, p);
            var client = s.GetString("client", "");
            Put($"{Tx("Hizmet", "Service")}  {(client == "booking_clinic_01" ? Tx("Klinik", "Clinic") : client)}  →  {s.GetString("host", "")}", 19, 174, 375, 32, 17, MenuStyle071.Muted, p);
            var hot = s.GetInt("hot", 0);
            var affected = s.GetBool("affected", false);
            Put($"{Tx("SLA", "SLA")}  {(hot >= grace ? Tx("Kesinti sürüyor", "Service interrupted") : affected ? Tx("Kurtarıldı · kesinti kayıtlı", "Restored · incident recorded") : Tx("Hizmet sağlıklı", "Service healthy"))}", 19, 205, 374, 32, 17, MenuStyle071.Ink, p);
            var elapsed = s.GetInt("elapsed", 0);
            Put($"{Tx("Saat", "Hour")}  {elapsed} / {hours}    ·    {Tx("Sıcak", "Hot")} {hot}/{grace}", 19, 239, 368, 31, 17, MenuStyle071.Gold, p);

            var closed = s.GetBool("closed", false);
            var tech = s.GetBool("tech", false);
            var entries = new (string id, string label, string act, bool ok)[]
            {
                ("Wait", Tx("Bir saat ilerle", "Advance one hour"), "advance", elapsed < hours),
                ("Founder", Tx("Kurucu: onar (1 saat)", "Founder: repair (1 hour)"), "founder", mode == "fault"),
                ("Tech", Tx("Sistemci: onar · kurucu serbest", "Engineer: repair · founder free"), "tech", mode == "fault" && tech),
                ("Power", mode == "off" ? Tx("Klimayı aç", "Power on") : Tx("Klimayı kapat", "Power off"), mode == "off" ? "on" : "off", mode != "fault"),
                ("Settle", Tx("Vardiyayı kapat · tahsil et", "Close shift · collect"), "close", elapsed == hours),
            };
            for (var i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                var b = Btn(e.id, e.label, () => ActOps(e.act), 19, 277 + i * 45, 367, 39, i == 0, p);
                b.interactable = !closed && e.ok && (i == 4 || elapsed < hours);
            }
            var result = tech ? Tx("Sistem uzmanı görevde.", "Systems engineer on staff.") : Tx("Sistem uzmanı istihdam edilmemiş.", "No systems engineer employed.");
            if (closed)
                result = $"{Tx("Tahsil edildi", "Collected")}  ${ManagementShift.Delta(s)}    ·    SLA  -${(affected ? Mathf.Min(credit, s.GetInt("fee", 0)) : 0)}";
            Put(result, 19, 506, 374, 32, 16, MenuStyle071.Gold, p);
            Put($"{Tx("Kurucu / sistemci iş saati", "Founder / engineer hours")}   {s.GetInt("founder", 0)} / {s.GetInt("technician", 0)}", 19, 542, 375, 32, 16, MenuStyle071.Muted, p);
            Btn("Store", Tx("Kaydet", "Save"), SaveGame, 19, 590, 170, 41, false, p);
            Btn("Exit", Tx("Şirket masası", "Company desk"), () => Section(0), 207, 590, 178, 41, false, p);
            Btn("Camera", "V   /   " + (CloseView ? "ISO" : "POV"), ToggleOps, 1081, 28, 157, 43);
        }

        public override void Hud()
        {
            base.Hud();
            if (CanManage())
            {
                Btn("OpsDesk", Tx("Sistem odası", "Server room"), OpenManagement, 965, 83, 287, 40);
                if (Sim.Management.Count > 0)
                    Put($"{Tx("Teknik oda", "Server room")}  ·  {Tx("Duvar kliması", "Wall AC")}  {Sim.Management.GetInt("temp", 22)} °C", 30, 108, 430, 32, 17, MenuStyle071.Ink);
            }
        }
    }
}
