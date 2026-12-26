using System.Globalization;
using System.Reflection;

namespace RemoteNow;

/// <summary>한국어가 원문, 영어는 i18n_en.tsv (원문 \t 영어). 언어 auto = Windows 표시 언어가 한국어면 한국어</summary>
public static class I18n
{
    static Dictionary<string, string> _en;
    public static bool English { get; private set; }

    public static void Init(string lang)
    {
        English = lang == "en" || (lang != "ko" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "ko");
        if (!English || _en != null) return;
        var en = new Dictionary<string, string>();
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("i18n_en.tsv");
        if (s == null) return;
        using var r = new StreamReader(s);
        string l;
        while ((l = r.ReadLine()) != null)
        {
            int t = l.IndexOf('\t');
            if (t > 0) en[l[..t].Replace("\\n", "\n")] = l[(t + 1)..].Replace("\\n", "\n");
        }
        _en = en;
    }

    public static string T(string ko) => English && _en != null && _en.TryGetValue(ko, out var e) ? e : ko;
}
