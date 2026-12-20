using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterEmote.Assets
{
    // Construct directly under the actual HUD, inactive until the input action fires.
    internal static class BuiltInUI
    {
        static readonly Color Ink = new Color32(14, 18, 27, 244);
        static readonly Color Orange = new Color32(255, 143, 63, 255);
        static readonly Color Cream = new Color32(255, 245, 212, 255);
        static Font font;
        internal static readonly string[] NamesZh = { "跳舞", "指向", "竖中指", "鼓掌", "害羞", "格里迪舞", "电臀舞", "敬礼", "蹲踢舞", "举牌" };
        internal static bool Chinese { get; private set; }
        internal static string Local(string en, string zh) => Chinese ? zh : en;
        internal static TMP_FontAsset FontAsset => HUDManager.Instance?.chatText?.font ?? TMP_Settings.defaultFontAsset;

        static RectTransform Node(Transform parent, string name, float w, float h, float x = 0, float y = 0)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }

        static RectTransform Root(Transform canvas, string name)
        {
            var r = Node(canvas, name, 0, 0);
            r.gameObject.SetActive(false);
            r.gameObject.AddComponent<HudScale>();
            if (!font)
            {
                var lang = Application.systemLanguage;
                Chinese = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("ALAN_TEAM.LethalChinese")
                    || lang == SystemLanguage.Chinese || lang == SystemLanguage.ChineseSimplified;
                if (Chinese) font = SignFont.LabelFont();
                if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return r;
        }

        static Image Panel(RectTransform r, Color c)
        {
            var g = r.gameObject.AddComponent<Image>();
            g.color = c;
            g.raycastTarget = false;
            return g;
        }

        static Text Label(RectTransform r, string text, int size, Color c)
        {
            var l = r.gameObject.AddComponent<Text>();
            l.font = font;
            l.color = c;
            l.alignment = TextAnchor.MiddleCenter;
            l.fontSize = size;
            l.raycastTarget = false;
            l.text = text;
            return l;
        }

        static TextMeshProUGUI Rich(RectTransform r, int size)
        {
            var l = r.gameObject.AddComponent<TextMeshProUGUI>();
            l.font = FontAsset;
            l.fontSize = size;
            l.richText = false;
            l.raycastTarget = false;
            l.alignment = TextAlignmentOptions.Center;
            return l;
        }

        internal static GameObject Wheel(Transform canvas)
        {
            var root = Root(canvas, "ShiftWheel");
            // Keep wheel rotations and label changes out of the main HUD batch.
            root.gameObject.AddComponent<Canvas>();
            var content = Node(root, "FunctionalContent", 0, 0);
            string[] names = { "DANCE", "POINT", "MIDDLE", "CLAP", "SHY", "GRIDDY", "TWERK", "SALUTE", "KICK", "SIGN" };
            for (int page = 0; page < 2; page++)
            {
                var group = Node(content, "Page" + (page + 1), 0, 0);
                group.gameObject.SetActive(page == 0);
                for (int i = 0; i < 8; i++)
                {
                    int n = page * 8 + i;
                    float angle = (i + .5f) * Mathf.PI / 4;
                    var segment = Node(group, "Sector", 800, 800);
                    segment.localRotation = Quaternion.Euler(0, 0, i * 45);
                    segment.gameObject.AddComponent<WheelArc>().color = n < names.Length ? Ink : new Color(0, 0, 0, .4f);
                    if (n >= names.Length) continue;
                    var cell = Node(group, names[n], 160, 116, Mathf.Cos(angle) * 294, Mathf.Sin(angle) * 294);
                    Label(Node(cell,"Key",130,60,0,24), n < 2 ? "LC" : (n+1 == 10 ? "0" : (n+1).ToString()), 43, Orange);
                    Label(Node(cell,"Name",157,42,0,-24),Chinese ? NamesZh[n] : names[n],27,Cream);
                }
            }
            var selection = Node(root, "SelectedEmote", 810, 810);
            var glow = Node(selection, "Highlight", 810, 810);
            glow.localRotation = Quaternion.Euler(0, 0, 45);
            var arc = glow.gameObject.AddComponent<WheelArc>();
            arc.selected = true;
            arc.color = Orange;
            selection.gameObject.SetActive(false);
            var graphics = Node(root, "Graphics", 0, 0);
            var hub = Node(graphics, "Hub", 380, 380).gameObject.AddComponent<WheelArc>();
            hub.hub = true;
            hub.color = Ink;
            var arrow = Node(graphics, "SelectionArrow", 0, 0);
            Panel(Node(arrow, "Tip", 12, 30, 0, 166), Orange);
            Label(Node(graphics,"EmoteInfo",300,150,0,14),"",30,Cream);
            Label(Node(graphics,"PageNumber",235,45,0,-84),"",23,Orange);
            return root.gameObject;
        }

        // One size per tick. Never enable the wheel, take focus or change cursor state here.
        internal static void WarmWheelFont(int step)
        {
            if (!font || !font.dynamic) return;
            switch (step)
            {
                case 0: font.RequestCharactersInTexture("LC03456789", 43); break;
                case 1: font.RequestCharactersInTexture(Chinese ? string.Concat(NamesZh) : "DANCEPOINTMIDDLECLAPSHYGRIDDYTWERKSALUTEKICKSIGN", 27); break;
                case 2: font.RequestCharactersInTexture(Local("<> Page 12/", "<> 第页 12/"), 23); break;
                case 3: font.RequestCharactersInTexture(Chinese ? "表情[]0123456789" + string.Concat(NamesZh) : "EMOTES[]0123456789", 30); break;
            }
        }

        internal static GameObject SignInput(Transform canvas)
        {
            var root = Root(canvas, "SignEditor");
            Panel(Node(root,"Backdrop",724,510), Ink);
            Panel(Node(root,"Stripe",724,7,0,253),Orange);
            Label(Node(root,"Heading",620,50,0,210),Local("CREW   /   MESSAGE BOARD", "船员留言板"),26,Orange);
            var sign = Node(root,"Sign",640,154,0,100);
            Panel(sign,Cream);
            var preview = Rich(Node(sign,"Text",605,140),42);
            preview.color = Ink;
            preview.enableAutoSizing = true;
            preview.fontSizeMin = 12;
            preview.fontSizeMax = 42;
            var field = Node(root,"InputField",640,105,0,-50);
            var bg = Panel(field,new Color32(43,49,63,255));
            bg.raycastTarget = true;
            var area = Node(field,"Text Area",612,94);
            area.gameObject.AddComponent<RectMask2D>();
            var hint = Rich(Node(area,"Placeholder",610,90),26);
            hint.text = Local("Type a message", "请输入留言");
            hint.font = SignFont.For(hint.font, hint.text);
            hint.color = Color.gray;
            var text = Rich(Node(area,"Text",610,90),28);
            text.color = Cream;
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = hint;
            input.richText = false;
            input.lineType = TMP_InputField.LineType.MultiLineNewline;
            input.characterLimit = 96;
            Label(Node(root,"CharsLeft",630,38,0,-128),"",20,Cream);
            foreach (string name in new[] {"Submit","Cancel"})
            {
                var r = Node(root,name,308,62,name=="Submit" ? -166 : 166,-193);
                var g = Panel(r,new Color32(56,57,66,255));
                g.raycastTarget = true;
                r.gameObject.AddComponent<Button>().targetGraphic = g;
                Label(Node(r,"Text",306,60),"",23,Cream);
            }
            return root.gameObject;
        }
    }

    internal sealed class HudScale : MonoBehaviour
    {
        void OnEnable()
        {
            var canvas = transform.parent?.GetComponentInParent<Canvas>();
            if (canvas == null || canvas.scaleFactor <= 0f) return;
            transform.localScale = Vector3.one * (Mathf.Min(Screen.height,Screen.width) / (1080f * canvas.scaleFactor));
        }
    }

    internal sealed class WheelArc : MaskableGraphic
    {
        internal bool selected, hub;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            raycastTarget = false;
            int steps = hub ? 80 : 16;
            for (int i = 0; i <= steps; i++)
            {
                float a = (hub ? 360f*i/steps : .6f+43.8f*i/steps)*Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                vh.AddVert(dir*(hub ? 0 : selected ? 383 : 197), color, Vector2.zero);
                vh.AddVert(dir*(hub ? 186 : 394), color, Vector2.zero);
                if (i==0) continue;
                int k=i*2;
                vh.AddTriangle(k-2,k,k-1);
                vh.AddTriangle(k-1,k,k+1);
            }
        }
    }
}
