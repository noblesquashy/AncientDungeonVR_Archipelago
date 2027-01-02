using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ADVRArchipelago
{
    /// <summary>
    /// The Archipelago windows of the main menu (SlotGate), built at runtime from the game's own menu pieces
    /// and placed in MainMenuCanvas next to the save slot window, so they look and point like the game's
    /// (layouts read from the scene with UnityPy, notes/advr-modding.md "Main menu"):
    ///   Question  a copy of the delete confirmation (ConfirmSaveSlotDeletion): "Is this an Archipelago save
    ///             slot?" Yes / No / Back, over the main menu's buttons as the game's own dialogs are.
    ///   Connect   a panel in the menu's style in place of the main menu: server, port, slot name and password
    ///             fields (the multiplayer room code box, made pressable like a key), the multiplayer join
    ///             window's keyboard (QWERTY, Del) with digit, symbol, Shift and Space keys copied from its own
    ///             keys, a status line, Back and Connect.
    /// Built when opened, destroyed when closed.
    /// </summary>
    public static class ApMenu
    {
        static readonly Color FieldColor = new(0.20f, 0.19f, 0.17f, 1f);
        static readonly Color FieldActiveColor = new(0.40f, 0.37f, 0.31f, 1f);
        static readonly Color GreenButton = new(0.30f, 0.42f, 0.35f, 1f);
        static readonly Color KeyColor = new(0.80f, 0.80f, 0.80f, 1f);
        static readonly Color KeyOnColor = new(0.55f, 0.75f, 0.60f, 1f);
        static readonly Color StatusColor = new(1f, 1f, 1f, 1f);
        static readonly Color ErrorColor = new(1f, 0.62f, 0.52f, 1f);

        const float PanelWidth = 75f, KeyRowPitch = 5.5f;

        class Field
        {
            public string Label, Placeholder, Value = "";
            public bool Secret;
            public Image Box;
            public TextMeshProUGUI Text;
        }

        static UIMainMenu _menu;
        static Transform _canvas;
        static GameObject _mainPart, _question, _form;
        static int _slot;
        static string _binding; // null: a fresh save
        static readonly List<Field> _fields = new();
        static readonly List<(TextMeshProUGUI label, string letter)> _letterKeys = new();
        static Image _shiftKey;
        static int _active;
        static bool _shift, _connecting;
        static float _connectStarted;
        static TextMeshProUGUI _status;

        public static bool IsOpen => _question != null || _form != null;

        // ---------- opening and closing ----------

        /// <summary>Opens the question (fresh save) or the connect window (bound save). False if the game's
        /// pieces weren't found; nothing stays half built.</summary>
        public static bool Open(UIMainMenu menu, int slot, string binding)
        {
            CloseAll();
            _menu = menu;
            _slot = slot;
            _binding = binding;
            try
            {
                var saveWindow = menu.windowSaveSlots;
                _canvas = saveWindow != null ? saveWindow.transform.parent : null;
                if (_canvas == null) throw new Exception("MainMenuCanvas not found");
                _mainPart = _canvas.Find("MainMenuPart")?.gameObject;
                saveWindow.SetActive(false);
                _canvas.Find("ConfirmSaveSlotDeletion")?.gameObject.SetActive(false);
                if (binding == null) BuildQuestion();
                else BuildForm();
                return true;
            }
            catch (Exception e)
            {
                APClientMod.Log.Error("[AP] menu: " + e);
                CloseAll();
                return false;
            }
        }

        public static void CloseAll()
        {
            if (_question != null) { try { UnityEngine.Object.Destroy(_question); } catch { } }
            if (_form != null) { try { UnityEngine.Object.Destroy(_form); } catch { } }
            _question = _form = null;
            _fields.Clear();
            _letterKeys.Clear();
            _status = null;
            _shiftKey = null;
            if (_connecting) { _connecting = false; APConnection.Stop(); }
            if (_mainPart != null) { try { _mainPart.SetActive(true); } catch { } }
        }

        // ---------- the question ----------

        static void BuildQuestion()
        {
            var src = _canvas.Find("ConfirmSaveSlotDeletion")?.gameObject ?? throw new Exception("ConfirmSaveSlotDeletion not found");
            _question = Clone(src, _canvas, "AP_SlotQuestion");
            var info = _question.transform.Find("InfoText")?.GetComponent<TextMeshProUGUI>() ?? throw new Exception("InfoText not found");
            info.text = $"Is Save Slot {_slot + 1} an Archipelago save slot?\n<size=75%>An Archipelago save connects to its room every time you start it.</size>";
            info.fontSize = 2.4f;

            var row = _question.transform.Find("LayoutButtons") ?? throw new Exception("LayoutButtons not found");
            var yesGo = row.Find("btnDeleteCancel")?.gameObject ?? throw new Exception("btnDeleteCancel not found");
            var noGo = row.Find("btnDeleteConfirm")?.gameObject ?? throw new Exception("btnDeleteConfirm not found");
            StripLayout(row.gameObject);
            var backGo = Clone(noGo, row, "btnBack");
            // Three buttons across the 59-wide row (the confirmation's own button size and look).
            Place(yesGo, 14.5f, -3.156f, 29f, 6.3125f, anchorLeftTop: true);
            Place(noGo, 37.25f, -3.156f, 13.5f, 6.3125f, anchorLeftTop: true);
            Place(backGo, 52.25f, -3.156f, 13.5f, 6.3125f, anchorLeftTop: true);
            SetButton(yesGo, "Yes, Archipelago", GreenButton, () => { CloseQuestion(); BuildFormSafe(); });
            SetButton(noGo, "No", GreenButton, () => { APClientMod.Log.Msg("[AP] menu: not an Archipelago save"); CloseAll(); SlotGate.ChoseVanilla(); });
            SetButton(backGo, "Back", GreenButton, () => CloseAll());
            _question.SetActive(true);
            APClientMod.Log.Msg("[AP] menu: question open");
        }

        static void CloseQuestion()
        {
            if (_question != null) UnityEngine.Object.Destroy(_question);
            _question = null;
        }

        static void BuildFormSafe()
        {
            try { BuildForm(); }
            catch (Exception e)
            {
                APClientMod.Log.Error("[AP] menu: connect window: " + e);
                CloseAll();
                Messages.Notice("Archipelago menu unavailable: connecting with the last used settings.");
                APClientMod.ConnectWithLastUsed();
                SlotGate.Connected();
            }
        }

        // ---------- the connect window ----------

        static void BuildForm()
        {
            var multi = _menu.multiplayerCanvas ?? throw new Exception("multiplayerCanvas not found");
            var join = multi.transform.Find("WindowCreateJoinLobby/LayoutVert") ?? throw new Exception("WindowCreateJoinLobby/LayoutVert not found");
            var keyboardSrc = join.Find("bgKeyboard")?.gameObject ?? throw new Exception("bgKeyboard not found");
            var boxSrc = join.Find("inputAndChangeRegion/inputRoomCode")?.GetComponent<Image>() ?? throw new Exception("inputRoomCode not found");
            var labelSrc = join.Find("txtDescriptionHowToConnect")?.gameObject ?? throw new Exception("txtDescriptionHowToConnect not found");
            var saveWindow = _menu.windowSaveSlots;
            var titleSrc = saveWindow.transform.Find("txtSelectSaveSlot")?.gameObject ?? throw new Exception("txtSelectSaveSlot not found");
            var confirm = _canvas.Find("ConfirmSaveSlotDeletion")?.gameObject ?? throw new Exception("ConfirmSaveSlotDeletion not found");
            var buttonSrc = confirm.transform.Find("LayoutButtons/btnDeleteCancel")?.gameObject ?? throw new Exception("btnDeleteCancel not found");
            var keySrc = keyboardSrc.transform.Find("KBtn_Q")?.gameObject ?? throw new Exception("KBtn_Q not found");

            // The panel: the confirmation window's background (the menu's grey panel), emptied.
            _form = Clone(confirm, _canvas, "AP_ConnectWindow");
            StripLayout(_form);
            for (int i = _form.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(_form.transform.GetChild(i).gameObject);

            float y = 2f;
            var title = Clone(titleSrc, _form.transform, "txtTitle");
            SetText(title, "Archipelago", -1f);
            Place(title, 0f, -(y + 2.6f), 70f, 5.2f);
            y += 5.2f;

            var stored = _binding != null ? Session.Peek(_binding) : null;
            var info = Clone(labelSrc, _form.transform, "txtInfo");
            SetText(info, _binding == null
                ? $"Save Slot {_slot + 1}: new Archipelago save. Enter your room and slot name."
                : $"Save Slot {_slot + 1} is an Archipelago save: connect to its room.", 1.8f);
            Place(info, 0f, -(y + 1.4f), 68f, 2.8f);
            y += 3.6f;

            _fields.Clear();
            bool sameServer = stored == null || string.Equals(stored.Server ?? "", APClientMod.ServerPref, StringComparison.OrdinalIgnoreCase);
            // Server and port apart (user, 2027-01-01; the friends test's first try put the port in the server
            // box). A new save starts with archipelago.gg and an empty port.
            var (host, port) = SplitAddress(stored?.Server ?? APClientMod.ServerPref);
            AddField("Server", "archipelago.gg", host.Length > 0 ? host : DefaultHost, false);
            AddField("Port", "e.g. 38281", port, false);
            AddField("Slot name", "the name in your YAML", stored?.SlotName ?? APClientMod.SlotNamePref, false);
            AddField("Password", "(none)", sameServer ? APClientMod.PasswordPref : "", true);
            if (_binding == Session.OfflineBinding) { _fields[FServer].Value = Session.OfflineBinding; _fields[FPort].Value = ""; }
            for (int i = 0; i < _fields.Count; i++)
            {
                var f = _fields[i];
                int index = i;
                var label = Clone(labelSrc, _form.transform, "txtLabel" + i);
                SetText(label, f.Label, 2.2f);
                var lt = label.GetComponent<TextMeshProUGUI>();
                if (lt != null) lt.alignment = TextAlignmentOptions.MidlineRight;
                Place(label, -24.5f, -(y + 2.1f), 14f, 4.2f);

                // A key, dressed as the room code box: pressing it makes the field the one being typed in.
                var box = Clone(keySrc, _form.transform, "btnField" + i);
                Place(box, 8.5f, -(y + 2.1f), 48f, 4.0f);
                f.Box = box.GetComponent<Image>();
                if (f.Box != null) { f.Box.sprite = boxSrc.sprite; f.Box.type = boxSrc.type; f.Box.color = FieldColor; }
                f.Text = box.GetComponentInChildren<TextMeshProUGUI>(true);
                if (f.Text != null)
                {
                    f.Text.fontSize = 2.6f;
                    f.Text.alignment = TextAlignmentOptions.MidlineLeft;
                    f.Text.margin = new Vector4(1.2f, 0f, 1.2f, 0f);
                    f.Text.richText = true;
                }
                SetButton(box, null, null, () => { _active = index; RefreshFields(); });
                y += FieldPitch;
            }
            _active = _fields.FindIndex(f => f.Value.Length == 0 && !f.Secret);
            if (_active < 0) _active = _fields.Count - 1;

            var status = Clone(labelSrc, _form.transform, "txtStatus");
            _status = status.GetComponent<TextMeshProUGUI>();
            SetText(status, "", 1.8f);
            Place(status, 0f, -(y + 2.3f), 68f, 4.6f);
            y += 5.0f;

            float kbHeight = BuildKeyboard(keyboardSrc, keySrc, y);
            y += kbHeight + 1.2f;

            var back = Clone(buttonSrc, _form.transform, "btnBack");
            var connect = Clone(buttonSrc, _form.transform, "btnConnect");
            Place(back, -15.6f, -(y + 2.8f), 28.7f, 5.55f);
            Place(connect, 15.3f, -(y + 2.8f), 29.3f, 5.55f);
            SetButton(back, "Back", GreenButton, () => { APClientMod.Log.Msg("[AP] menu: back"); CloseAll(); });
            SetButton(connect, "Connect", GreenButton, OnConnect);
            y += 5.55f + 2f;

            var rt = _form.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(PanelWidth, y);
            rt.anchoredPosition = new Vector2(0f, -0.4f);

            RefreshFields();
            if (_mainPart != null) _mainPart.SetActive(false);
            _form.SetActive(true);
            APClientMod.Log.Msg($"[AP] menu: connect window open ({PanelWidth}x{y:0.#}, {_letterKeys.Count} letter keys)");
        }

        const int FServer = 0, FPort = 1, FSlot = 2, FPassword = 3;
        const string DefaultHost = "archipelago.gg";
        const float FieldPitch = 4.8f; // four rows (was three at 5.2): the window grows by 3.6

        /// <summary>"host:port" -> (host, port); a missing or non-numeric port -> (the whole text, "").</summary>
        static (string host, string port) SplitAddress(string address)
        {
            address = (address ?? "").Trim();
            int colon = address.LastIndexOf(':');
            if (colon > 0 && colon < address.Length - 1 && address.Substring(colon + 1).All(char.IsDigit))
                return (address.Substring(0, colon), address.Substring(colon + 1));
            return (address, "");
        }

        static void AddField(string label, string placeholder, string value, bool secret)
            => _fields.Add(new Field { Label = label, Placeholder = placeholder, Value = value ?? "", Secret = secret });

        /// <summary>The multiplayer keyboard, copied: its rows move down one, a digit row goes on top and a row
        /// of Shift, symbols and Space below. Returns its height.</summary>
        static float BuildKeyboard(GameObject src, GameObject keySrc, float top)
        {
            var kb = Clone(src, _form.transform, "AP_Keyboard");
            _letterKeys.Clear();
            var qRowX = new List<float>();
            float delX = 18.595f, delWidth = 7.87f;
            foreach (var button in kb.GetComponentsInChildren<Button>(true))
            {
                var go = button.gameObject;
                if (!go.name.StartsWith("KBtn_")) continue;
                string key = go.name.Substring(5);
                var rt = go.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, rt.anchoredPosition.y - KeyRowPitch);
                if (key.Equals("Del", StringComparison.OrdinalIgnoreCase))
                {
                    delX = rt.anchoredPosition.x;
                    delWidth = rt.sizeDelta.x;
                    SetButton(go, null, null, () => Type("del"));
                    continue;
                }
                if (key.Length != 1 || !char.IsLetter(key[0])) continue;
                if ("QWERTYUIOP".Contains(key)) qRowX.Add(rt.anchoredPosition.x);
                var label = go.GetComponentInChildren<TextMeshProUGUI>(true);
                _letterKeys.Add((label, key));
                SetButton(go, null, null, () => Type(_shift ? key.ToUpperInvariant() : key.ToLowerInvariant()));
            }
            qRowX.Sort();
            if (qRowX.Count < 10) throw new Exception($"keyboard: {qRowX.Count} keys in the Q row");

            float rowTop = -4.33f;
            string digits = "1234567890";
            for (int i = 0; i < 10; i++)
            {
                string d = digits[i].ToString();
                var k = Clone(keySrc, kb.transform, "KBtn_" + d);
                Place(k, qRowX[i], rowTop, 5f, 5f);
                SetButton(k, d, null, () => Type(d));
            }

            float bottom = rowTop - 4 * KeyRowPitch;
            float left = -29.97f + 0.6f;
            var shift = Clone(keySrc, kb.transform, "KBtn_Shift");
            Place(shift, left + delWidth / 2f, bottom, delWidth, 5f);
            SetButton(shift, "Shift", null, () => { _shift = !_shift; RefreshKeys(); });
            _shiftKey = shift.GetComponent<Image>();
            SetFont(shift, 2.4f);
            float x = left + delWidth + 0.6f;
            foreach (var sym in new[] { ".", ":", "-", "_", "/" })
            {
                string s = sym;
                var k = Clone(keySrc, kb.transform, "KBtn_" + s);
                Place(k, x + 2.5f, bottom, 5f, 5f);
                SetButton(k, s, null, () => Type(s));
                x += 5.6f;
            }
            float spaceWidth = 29.97f - 0.6f - x;
            var space = Clone(keySrc, kb.transform, "KBtn_Space");
            Place(space, x + spaceWidth / 2f, bottom, spaceWidth, 5f);
            SetButton(space, "Space", null, () => Type(" "));
            SetFont(space, 2.4f);

            float height = -bottom + 2.5f + 1.9f;
            var kbRect = kb.GetComponent<RectTransform>();
            Place(kb, 0f, -(top + height / 2f), kbRect.sizeDelta.x, height);
            RefreshKeys();
            return height;
        }

        // ---------- typing ----------

        static void Type(string key)
        {
            if (_fields.Count == 0 || _active < 0 || _active >= _fields.Count) return;
            var f = _fields[_active];
            if (key == "del") { if (f.Value.Length > 0) f.Value = f.Value.Substring(0, f.Value.Length - 1); }
            else if (f.Value.Length < 64) f.Value += key;
            RefreshFields();
        }

        static void RefreshFields()
        {
            for (int i = 0; i < _fields.Count; i++)
            {
                var f = _fields[i];
                bool active = i == _active;
                if (f.Box != null) f.Box.color = active ? FieldActiveColor : FieldColor;
                if (f.Text == null) continue;
                string shown = f.Secret ? new string('*', f.Value.Length) : Escape(f.Value);
                string caret = active ? "<color=#ffffffa0>_</color>" : "";
                f.Text.text = f.Value.Length == 0 && !active ? $"<color=#ffffff60>{Escape(f.Placeholder)}</color>" : shown + caret;
            }
        }

        static void RefreshKeys()
        {
            foreach (var (label, letter) in _letterKeys)
                if (label != null) label.text = _shift ? letter.ToUpperInvariant() : letter.ToLowerInvariant();
            if (_shiftKey != null) _shiftKey.color = _shift ? KeyOnColor : KeyColor;
        }

        static string Escape(string s) => (s ?? "").Replace("<", "<noparse><</noparse>");

        // ---------- connecting ----------

        static void OnConnect()
        {
            string host = _fields[FServer].Value.Trim(), port = _fields[FPort].Value.Trim();
            string slotName = _fields[FSlot].Value.Trim(), password = _fields[FPassword].Value;
            bool offline = host.Equals(Session.OfflineBinding, StringComparison.OrdinalIgnoreCase);
            if (host.Length == 0) { Status("Enter the server address, e.g. archipelago.gg.", true); _active = FServer; RefreshFields(); return; }
            if (!offline && host.All(char.IsDigit))
            { Status("That looks like a port: type it in the Port box, and the address (e.g. archipelago.gg) in Server.", true); _active = FServer; RefreshFields(); return; }
            if (port.Length > 0 && (!port.All(char.IsDigit) || !int.TryParse(port, out var portNumber) || portNumber < 1 || portNumber > 65535))
            { Status("The port is a number from 1 to 65535 (the room page shows it).", true); _active = FPort; RefreshFields(); return; }
            // An empty port: whatever the server box says (host:port still works), else Archipelago's 38281.
            string server = offline ? Session.OfflineBinding : port.Length > 0 ? SplitAddress(host).host + ":" + port : host;
            if (!offline && slotName.Length == 0) { Status("Enter your slot name (the name in your YAML).", true); _active = FSlot; RefreshFields(); return; }
            if (offline)
            {
                if (_binding != null && _binding != Session.OfflineBinding) { Status("This save belongs to an online seed: enter its server.", true); return; }
                APClientMod.Connect(server, slotName, password);
                Finish("offline test mode");
                return;
            }
            if (_binding == Session.OfflineBinding) { Status("This save was made in offline test mode: enter \"offline\" as the server.", true); return; }
            APClientMod.Connect(server, slotName, password);
            _connecting = true;
            _connectStarted = Time.unscaledTime;
            Status($"Connecting to {server}...", false);
        }

        /// <summary>Every frame (APClientMod.OnUpdate): follows the connection while the window waits.</summary>
        public static void Tick()
        {
            if (!_connecting || _form == null) return;
            try
            {
                switch (APConnection.State)
                {
                    case APConnection.Status.Connected:
                        _connecting = false;
                        if (_binding != null && APConnection.Binding != _binding)
                        {
                            APConnection.Stop();
                            APClientMod.Log.Msg($"[AP] menu: connected to {APConnection.Binding}, but this save belongs to {_binding}");
                            Status("This save belongs to another seed or slot: connect to the room it was made with.", true);
                            return;
                        }
                        Finish($"connected as {APConnection.SlotName}");
                        return;
                    case APConnection.Status.Refused:
                        _connecting = false;
                        Status("Refused: " + Tidy(APConnection.LastError) + ". Check the slot name and password.", true);
                        return;
                    case APConnection.Status.Off:
                        _connecting = false;
                        return;
                    default:
                        if (!string.IsNullOrEmpty(APConnection.LastError) && Time.unscaledTime - _connectStarted > 2f)
                            Status($"Can't reach the server ({Tidy(APConnection.LastError)}). Still trying; check the address.", true);
                        return;
                }
            }
            catch (Exception e) { APClientMod.Log.Warning("[AP] menu tick: " + e.Message); }
        }

        static void Finish(string how)
        {
            APClientMod.Log.Msg($"[AP] menu: {how}; starting save slot {_slot}");
            _connecting = false; // the connection stays up
            CloseAll();
            SlotGate.Connected();
        }

        static string Tidy(string error)
        {
            if (string.IsNullOrEmpty(error)) return "no answer";
            error = error.Replace("refused: ", "").Replace("[", "").Replace("]", "").Replace("\"", "");
            return error.Length > 60 ? error.Substring(0, 60) + "..." : error;
        }

        static void Status(string text, bool error)
        {
            if (_status == null) return;
            _status.text = Escape(text);
            _status.color = error ? ErrorColor : StatusColor;
        }

        // ---------- building blocks ----------

        static GameObject Clone(GameObject src, Transform parent, string name)
        {
            var go = UnityEngine.Object.Instantiate(src, parent, false);
            go.name = name;
            go.SetActive(true);
            // Texts set from the language file on enable would overwrite ours; the delete button script and
            // layout of the copies aren't wanted either.
            foreach (var c in go.GetComponentsInChildren<LocalizationKey>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<UIMainMenu_ButtonDeleteSaveSlot>(true)) UnityEngine.Object.DestroyImmediate(c);
            return go;
        }

        static void StripLayout(GameObject go)
        {
            foreach (var c in go.GetComponents<LayoutGroup>()) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in go.GetComponents<ContentSizeFitter>()) UnityEngine.Object.DestroyImmediate(c);
        }

        /// <summary>Centre (x, y) and size. Default anchor: the parent's top centre (y counts down from the top);
        /// anchorLeftTop: the parent's top left.</summary>
        static void Place(GameObject go, float x, float y, float width, float height, bool anchorLeftTop = false)
        {
            var rt = go.GetComponent<RectTransform>();
            var anchor = anchorLeftTop ? new Vector2(0f, 1f) : new Vector2(0.5f, 1f);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(x, y);
            var le = go.GetComponent<LayoutElement>();
            if (le != null) UnityEngine.Object.DestroyImmediate(le);
        }

        static void SetText(GameObject go, string text, float size)
        {
            var t = go.GetComponent<TextMeshProUGUI>() ?? go.GetComponentInChildren<TextMeshProUGUI>(true);
            if (t == null) return;
            t.text = text;
            if (size > 0f) t.fontSize = size;
        }

        static void SetFont(GameObject go, float size)
        {
            var t = go.GetComponentInChildren<TextMeshProUGUI>(true);
            if (t != null) t.fontSize = size;
        }

        /// <summary>Replaces a copied button's click (its old calls point at the game's windows) with ours;
        /// optionally sets its label and colour.</summary>
        static void SetButton(GameObject go, string label, Color? color, Action onClick)
        {
            var button = go.GetComponent<Button>() ?? throw new Exception(go.name + " has no Button");
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(new Action(() =>
            {
                try { onClick(); }
                catch (Exception e) { APClientMod.Log.Error($"[AP] menu button {go.name}: {e}"); }
            })));
            if (label != null) SetText(go, label, -1f);
            if (color.HasValue)
            {
                var image = go.GetComponent<Image>();
                if (image != null) image.color = color.Value;
            }
        }
    }
}
