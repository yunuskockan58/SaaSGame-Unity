using System.Collections.Generic;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.UI;
using System.Linq;
using UnityEngine.UI;

/// <summary>A company already running: live product, two subscribers, one employee at a desk and a stocked cabinet.</summary>
public static class QaCompany
{
    public static void Open(Menu080 menu, Dictionary<string, object> profile)
    {
        menu.BeginOffice(profile);
        var s = menu.Sim;
        s.CompanyEventsBook = new Dictionary<string, object> { ["next"] = 999 };
        s.Product = true;
        s.Phase = 8;
        s.Day = 2;
        s.Time = 8;
        s.Cash = 4000;
        s.Trust = 82;
        s.Capacity = 2;
        s.Load = 2;
        s.Sales = 410;
        s.Selected = 0;
        s.Invoice = 480;
        s.Backup = 1;
        s.Queue = 8;
        s.Subscribers = new Dictionary<string, object>();
        OfficeClock.Ensure(s.State);
        s.Office["day"] = 2;
        s.Office["minute"] = 540.0;
        s.Office["history"] = new Dictionary<string, object> { ["clients"] = 1, ["custom"] = 0, ["revenue"] = 480 };
        s.EnsureLayoutScope();
        SaasSubscribers.OpenDay(s.State);
        ProductPortfolio.InheritBooking(s.State);
        var desk = $"i{s.Studio.GetInt("next", 1)}";
        if (!s.Recruit("support", 0)
            || !s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "desk", ["pos"] = new List<object> { 6, 5 }, ["pc_tier"] = 0, ["rot"] = 0 })
            || !s.StudioAction(new Dictionary<string, object> { ["op"] = "assign", ["id"] = desk, ["worker"] = "support" })
            || !s.StudioAction(new Dictionary<string, object> { ["op"] = "put", ["kind"] = "rack", ["pos"] = new List<object> { 6, 2 }, ["rot"] = 1 }))
            throw new System.InvalidOperationException("The running company could not be set up");
        ModularRacks.StockOldCabinets(s.State);
        menu.SyncStudio();
        menu.Refresh();
    }

    /// <summary>Presses a button the player could press. False when it is missing or greyed out.</summary>
    public static bool Click(Menu080 menu, string name)
    {
        var button = menu.Paper.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == name);
        if (button == null || !button.interactable) return false;
        button.onClick.Invoke();
        return true;
    }

    /// <summary>On the open product page: talks until the given number of clues is known, then plans what customers want.</summary>
    public static void PrepareRelease(Menu080 menu, int clues)
    {
        var s = menu.Sim.State;
        while (CustomerTaste.Clues(s, "booking") < clues && Click(menu, "StudioInterview")) { }
        menu.Sim.Time = 8;
        menu.Refresh();
        var market = CustomerTaste.Market(s, "booking");
        var wish = CustomerTaste.Points("booking", market);
        foreach (var axis in ProductStudio.Axes)
            while (Click(menu, "StudioLess_" + axis)) { }
        for (var i = 0; i < wish.Length; i++)
            for (var n = 0; n < wish[i]; n++) Click(menu, "StudioMore_" + ProductStudio.Axes[i]);
        foreach (var id in CustomerTaste.Wanted("booking", market).Except(ProductStudioPanel.EnsureDraft(menu).GetList("features").Select(f => f.ToString())).ToList())
            Click(menu, "StudioFeat_" + id);
    }
}
