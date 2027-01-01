using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace KcdNeuralEdition.UiTests;

public static class Ui
{
    public static AutomationElement WaitForId(AutomationElement root, string automationId, int timeoutMs = 15000)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            try
            {
                var el = root.FindFirstDescendant(cf => cf.ByAutomationId(automationId));
                if (el is not null && !el.IsOffscreen)
                {
                    return el;
                }
            }
            catch { }
            Thread.Sleep(100);
        }
        throw new TimeoutException($"Element with AutomationId '{automationId}' was not found within {timeoutMs} ms.");
    }

    public static string WaitForText(AutomationElement root, string automationId, Func<string, bool> predicate, int timeoutMs = 15000)
    {
        var sw = Stopwatch.StartNew();
        var last = "";
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            try
            {
                var el = root.FindFirstDescendant(cf => cf.ByAutomationId(automationId));
                if (el is not null)
                {
                    var name = el.Name ?? "";
                    if (name.Length == 0)
                    {
                        try { name = el.AsTextBox().Text; } catch { }
                    }
                    last = name;
                    if (predicate(name))
                    {
                        return name;
                    }
                }
            }
            catch { }
            Thread.Sleep(150);
        }
        throw new TimeoutException($"Text of '{automationId}' did not satisfy the condition within {timeoutMs} ms. Last value: '{last}'.");
    }

    public static string Text(AutomationElement root, string automationId) => WaitForId(root, automationId).Name ?? "";

    public static void Invoke(AutomationElement element)
    {
        try
        {
            element.AsButton().Invoke();
        }
        catch
        {
            element.AsButton().Click();
        }
    }

    public static void InvokeById(AutomationElement root, string automationId)
    {
        var el = WaitForId(root, automationId);
        Invoke(el);
    }

    /// <summary>Waits until the button is enabled and invokes it (prevents clicking a disabled button whose CanExecute
    /// has not been re-queried yet).</summary>
    public static void InvokeWhenEnabled(AppSession session, string automationId, int timeoutMs = 15000)
    {
        WaitUntil(() => WaitForId(session.Main, automationId, 1000).IsEnabled, timeoutMs);
        Invoke(WaitForId(session.Main, automationId));
    }

    public static void ClickNav(AppSession session, string navId)
    {
        try { session.Main.SetForeground(); } catch { }
        var nav = WaitForId(session.Main, navId);
        var radio = nav.AsRadioButton();
        radio.Focus();
        radio.Click();
        Thread.Sleep(250);
        try
        {
            if (radio.IsChecked != true)
            {
                radio.Click();
                Thread.Sleep(300);
            }
        }
        catch { }
    }

    public static AutomationElement WaitForAnyWindowElement(AppSession session, string automationId, int timeoutMs = 20000)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            foreach (var root in SearchRoots(session))
            {
                try
                {
                    var el = root.FindFirstDescendant(cf => cf.ByAutomationId(automationId));
                    if (el is not null)
                    {
                        return el;
                    }
                }
                catch { }
            }
            Thread.Sleep(150);
        }
        var windows = string.Join(" | ", GetNativeWindows(session.ProcessId).Select(w => $"{w.ClassName}:{w.Title}"));
        throw new TimeoutException($"No window of the process contains AutomationId '{automationId}' (timeout {timeoutMs} ms). Windows: {windows}");
    }

    public static bool AnyWindowHasElement(AppSession session, string automationId)
    {
        foreach (var root in SearchRoots(session))
        {
            try
            {
                if (root.FindFirstDescendant(cf => cf.ByAutomationId(automationId)) is not null)
                {
                    return true;
                }
            }
            catch { }
        }
        return false;
    }

    private static IEnumerable<AutomationElement> SearchRoots(AppSession session)
    {
        yield return session.Main;
        foreach (var w in SafeTopLevelWindows(session))
        {
            yield return w;
        }
    }

    public static IReadOnlyList<Window> SafeTopLevelWindows(AppSession session)
    {
        try
        {
            var children = session.Automation.GetDesktop().FindAllChildren(cf => cf.ByProcessId(session.ProcessId));
            return children.Where(c => c is not null).Select(c => c.AsWindow()).Where(w => w is not null).ToList()!;
        }
        catch
        {
            return [];
        }
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int maxCount);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int maxCount);

    public static IReadOnlyList<(IntPtr Hwnd, string ClassName, string Title)> GetNativeWindows(int processId)
    {
        var list = new List<(IntPtr, string, string)>();
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var pid);
            if (pid == (uint)processId && IsWindowVisible(h))
            {
                var cls = new StringBuilder(256);
                var title = new StringBuilder(512);
                GetClassName(h, cls, cls.Capacity);
                GetWindowText(h, title, title.Capacity);
                list.Add((h, cls.ToString(), title.ToString()));
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public static IntPtr WaitForNativeWindow(int processId, string className, int timeoutMs = 20000, IntPtr? excludeHandle = null)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            foreach (var w in GetNativeWindows(processId))
            {
                if (string.Equals(w.ClassName, className, StringComparison.OrdinalIgnoreCase) && w.Hwnd != excludeHandle)
                {
                    return w.Hwnd;
                }
            }
            Thread.Sleep(120);
        }
        var windows = string.Join(" | ", GetNativeWindows(processId).Select(w => $"{w.ClassName}:{w.Title}"));
        throw new TimeoutException($"Native window '{className}' did not appear within {timeoutMs} ms. Windows: {windows}");
    }

    public static string LastMessageBoxText { get; private set; } = "";

    /// <summary>Dismisses a native MessageBox (#32770) belonging to the application process; returns its window handle.</summary>
    public static IntPtr DismissMessageBox(AppSession session, int timeoutMs = 20000, IntPtr? excludeHandle = null)
    {
        var hwnd = WaitForNativeWindow(session.ProcessId, "#32770", timeoutMs, excludeHandle);
        var dialog = session.Automation.FromHandle(hwnd);
        try
        {
            LastMessageBoxText = string.Join(" | ", dialog.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Select(t => t.Name));
        }
        catch { LastMessageBoxText = ""; }
        var buttons = dialog.FindAllDescendants(cf => cf.ByControlType(ControlType.Button));
        if (buttons.Length == 0)
        {
            throw new InvalidOperationException("MessageBox has no buttons.");
        }
        Invoke(buttons[0]);
        Thread.Sleep(300);
        return hwnd;
    }

    public static void SelectComboItem(AppSession session, AutomationElement comboElement, string nameContains, int timeoutMs = 10000)
    {
        var combo = comboElement.AsComboBox();
        combo.Expand();
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            try
            {
                // Direct children exposed by the combo box.
                var items = combo.Items;
                var match = items.FirstOrDefault(i => (i.Name ?? "").Contains(nameContains, StringComparison.OrdinalIgnoreCase));
                if (match is not null)
                {
                    SelectItem(match);
                    Thread.Sleep(250);
                    try { combo.Collapse(); } catch { }
                    return;
                }
            }
            catch { }
            // WPF popups live in a separate popup HWND; search all process windows for a list item.
            foreach (var root in SearchRoots(session))
            {
                try
                {
                    var items = root.FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem));
                    var match = items.FirstOrDefault(i =>
                    {
                        try { return (i.Name ?? "").Contains(nameContains, StringComparison.OrdinalIgnoreCase); } catch { return false; }
                    });
                    if (match is not null)
                    {
                        SelectItem(match);
                        Thread.Sleep(250);
                        try { combo.Collapse(); } catch { }
                        return;
                    }
                }
                catch { }
            }
            Thread.Sleep(150);
        }
        var seen = new List<string>();
        try { foreach (var i in combo.Items) seen.Add("combo:" + i.Name + "/" + i.ControlType); } catch { }
        foreach (var root in SearchRoots(session))
        {
            try { seen.AddRange(root.FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem)).Select(i => { try { return "li:" + i.Name; } catch { return "li:?"; } })); } catch { }
        }
        try { combo.Collapse(); } catch { }
        throw new TimeoutException($"ComboBox item containing '{nameContains}' was not found. Seen: {string.Join(" | ", seen.Distinct().Take(30))}");
    }

    private static void SelectItem(AutomationElement item)
    {
        try
        {
            if (item.Patterns.SelectionItem.PatternOrDefault is { } selection)
            {
                selection.Select();
                return;
            }
        }
        catch { }
        item.Click();
    }

    public static void SetCheckBox(AutomationElement element, bool value)
    {
        var checkBox = element.AsCheckBox();
        if (checkBox.IsChecked == value)
        {
            return;
        }
        if (checkBox.Patterns.Toggle.PatternOrDefault is { } toggle)
        {
            toggle.Toggle();
        }
        else
        {
            element.Click();
        }
        Thread.Sleep(100);
    }

    public static void SetText(AutomationElement element, string value)
    {
        var box = element.AsTextBox();
        box.Focus();
        box.Text = value;
        Thread.Sleep(100);
    }

    public static void WaitUntil(Func<bool> condition, int timeoutMs = 10000, int pollMs = 100)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            try
            {
                if (condition()) return;
            }
            catch { }
            Thread.Sleep(pollMs);
        }
        throw new TimeoutException($"Condition was not met within {timeoutMs} ms.");
    }

    public static bool IsProcessAlive(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch
        {
            return false;
        }
    }
}
