using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;

namespace CodeShare.Desktop.Helpers;

public static class EditorTheme
{
    // VS Code Dark+ palette
    static readonly Color Keyword    = (Color)ColorConverter.ConvertFromString("#C586C0");   // purple
    static readonly Color Type       = (Color)ColorConverter.ConvertFromString("#4EC9B0");   // teal
    static readonly Color String     = (Color)ColorConverter.ConvertFromString("#CE9178");   // orange-brown
    static readonly Color Number     = (Color)ColorConverter.ConvertFromString("#B5CEA8");   // light green
    static readonly Color Comment    = (Color)ColorConverter.ConvertFromString("#6A9955");   // green
    static readonly Color Preproc    = (Color)ColorConverter.ConvertFromString("#C586C0");   // purple
    static readonly Color XmlTag     = (Color)ColorConverter.ConvertFromString("#569CD6");   // blue
    static readonly Color XmlAttr    = (Color)ColorConverter.ConvertFromString("#9CDCFE");   // light blue
    static readonly Color XmlVal     = (Color)ColorConverter.ConvertFromString("#CE9178");   // orange
    static readonly Color XmlEntity  = (Color)ColorConverter.ConvertFromString("#569CD6");
    static readonly Color XmlCData   = (Color)ColorConverter.ConvertFromString("#D7BA7D");   // yellow
    static readonly Color Punct      = (Color)ColorConverter.ConvertFromString("#D4D4D4");   // light gray
    static readonly Color Method     = (Color)ColorConverter.ConvertFromString("#DCDCAA");   // yellow
    static readonly Color Param      = (Color)ColorConverter.ConvertFromString("#9CDCFE");   // light blue
    static readonly Color Regex      = (Color)ColorConverter.ConvertFromString("#D16969");   // red

    public static void Apply(TextEditor editor)
    {
        // Current line highlight
        editor.TextArea.TextView.CurrentLineBackground = new SolidColorBrush(Color.FromArgb(25, 255, 255, 255));
        editor.TextArea.TextView.CurrentLineBorder = new Pen(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), 1);

        // Selection colors
        editor.TextArea.SelectionBrush = new SolidColorBrush(Color.FromArgb(80, 38, 79, 120));
        editor.TextArea.SelectionForeground = null;
        editor.TextArea.SelectionBorder = new Pen(new SolidColorBrush(Color.FromArgb(60, 38, 79, 120)), 1);
    }

    public static void ApplyToHighlighting(IHighlightingDefinition? highlighting)
    {
        if (highlighting == null) return;

        foreach (var color in highlighting.NamedHighlightingColors)
        {
            ApplyColor(color);
        }

        if (highlighting.MainRuleSet != null)
        {
            foreach (var rule in highlighting.MainRuleSet.Rules)
            {
                ApplyColor(rule.Color);
            }
            foreach (var span in highlighting.MainRuleSet.Spans)
            {
                ApplyColor(span.SpanColor);
                ApplyColor(span.StartColor);
                ApplyColor(span.EndColor);
                if (span.RuleSet != null)
                {
                    foreach (var rule in span.RuleSet.Rules)
                        ApplyColor(rule.Color);
                    foreach (var innerSpan in span.RuleSet.Spans)
                    {
                        ApplyColor(innerSpan.SpanColor);
                        ApplyColor(innerSpan.StartColor);
                        ApplyColor(innerSpan.EndColor);
                    }
                }
            }
        }
    }

    private static void ApplyColor(HighlightingColor? color)
    {
        if (color == null) return;

        var name = color.Name?.ToLowerInvariant() ?? "";

        // Map AvalonEdit color names to VS Code Dark+ colors
        if (MatchesAny(name, "comment", "xml doc comment", "xmldoc"))
        {
            Set(color, Comment, italic: true);
        }
        else if (MatchesAny(name, "string", "char", "stringliteral"))
        {
            Set(color, String);
        }
        else if (MatchesAny(name, "preprocessor", "directive"))
        {
            Set(color, Preproc);
        }
        else if (MatchesAny(name, "keyword", "keywords", "thisorbasereference",
            "gototargetstatement", "contextkeywords", "exceptionkeywords",
            "checkedunchecked", "unsafefixed", "valueTypes", "referenceTypes",
            "nullkeyword", "modifiers", "accessmodifiers", "namespacekeywords",
            "getterset", "truenull", "truefalse"))
        {
            Set(color, Keyword);
        }
        else if (MatchesAny(name, "number", "numberliteral", "digits"))
        {
            Set(color, Number);
        }
        else if (MatchesAny(name, "methodcall", "methodname"))
        {
            Set(color, Method);
        }
        else if (MatchesAny(name, "typeidentifier", "typename", "type", "class",
            "struct", "interface", "enum", "delegate", "valuetypes",
            "referencetypes", "referencetypekeywords", "valuetypekeywords"))
        {
            Set(color, Type);
        }
        else if (MatchesAny(name, "variable", "parameter", "identifier"))
        {
            Set(color, Param);
        }
        else if (MatchesAny(name, "regex"))
        {
            Set(color, Regex);
        }
        else if (MatchesAny(name, "punctuation", "bracket", "delimiter"))
        {
            Set(color, Punct);
        }
        // XML/XAML specific
        else if (MatchesAny(name, "xmltag", "xmldelimiter", "htmltag"))
        {
            Set(color, XmlTag);
        }
        else if (MatchesAny(name, "xmlattribute", "htmlattribute", "attributename"))
        {
            Set(color, XmlAttr);
        }
        else if (MatchesAny(name, "xmlattributevalue", "attributevalue", "htmlattributevalue"))
        {
            Set(color, XmlVal);
        }
        else if (MatchesAny(name, "xmlentity", "entity"))
        {
            Set(color, XmlEntity);
        }
        else if (MatchesAny(name, "xmlcdata", "cdata"))
        {
            Set(color, XmlCData);
        }
        else if (MatchesAny(name, "xmlname", "xmlstring"))
        {
            Set(color, XmlVal);
        }
        else if (name.Contains("comment"))
        {
            Set(color, Comment, italic: true);
        }
        else if (name.Contains("string") || name.Contains("char"))
        {
            Set(color, String);
        }
        else if (name.Contains("keyword") || name.Contains("key word"))
        {
            Set(color, Keyword);
        }
        else if (name.Contains("number") || name.Contains("digit"))
        {
            Set(color, Number);
        }
    }

    private static bool MatchesAny(string name, params string[] candidates)
    {
        foreach (var c in candidates)
        {
            if (name == c || name.Replace(" ", "") == c)
                return true;
        }
        return false;
    }

    private static void Set(HighlightingColor color, Color fg, bool italic = false, bool bold = false)
    {
        color.Foreground = new SimpleHighlightingBrush(fg);
        color.FontStyle = italic ? FontStyles.Italic : null;
        color.FontWeight = bold ? FontWeights.Bold : null;
    }

    private class SimpleHighlightingBrush : HighlightingBrush
    {
        private readonly SolidColorBrush _brush;

        public SimpleHighlightingBrush(Color color)
        {
            _brush = new SolidColorBrush(color);
            _brush.Freeze();
        }

        public override Brush GetBrush(ITextRunConstructionContext context) => _brush;

        public override string ToString() => _brush.Color.ToString();
    }
}
