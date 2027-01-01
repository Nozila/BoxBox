using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Supported origin formats for imported memory text.
    public enum ImportSource
    {
        Auto,
        ClaudeCode,
        Codex,
        GeminiCli,
        OpenClaw,
        Hermes,
        Pasted
    }

    /// Classified memory item type. Secrets are never returned inside Items.
    public enum ImportKind
    {
        Person,
        Preference,
        Project,
        Instruction,
        Secret
    }

    /// One raw memory text blob paired with its origin and optional relative file hint.
    public sealed class ImportInput
    {
        public string Text;
        public ImportSource Source;
        public string FileHint;
    }

    /// One parsed, sanitized memory item. AutoRemember is always false for Instruction items.
    public sealed class ImportItem
    {
        public string Text;
        public string Date;
        public ImportSource Source;
        public ImportKind Kind;
        public bool AutoRemember;
    }

    /// Output of parsing or merging external agent memories.
    public sealed class ImportResult
    {
        public readonly List<ImportItem> Items = new List<ImportItem>();
        public int SecretsSkipped;
        public int DuplicatesRemoved;
        public bool Truncated;
    }

    /// Pure text parser that imports memories from other assistants without touching disk or folders.
    public static class MemoryImport
    {
        const int MaxInputChars = 512 * 1024;
        const int MaxItems = 1000;
        const int MaxItemChars = 1200;

        static readonly Regex RxIsoDate = new Regex(@"\b(20\d{2}-\d{2}-\d{2})\b");
        static readonly Regex RxBrDate = new Regex(@"\b(\d{2})/(\d{2})/(20\d{2})\b");
        static readonly Regex RxBullet = new Regex(@"^\s*(?:[-*•+]|\d+[.)])\s+(.+)$");
        static readonly Regex RxHtmlComment = new Regex(@"<!--([\s\S]*?)-->");
        static readonly Regex RxHeading = new Regex(@"^\s{0,3}#{1,6}\s+(.+?)\s*#*\s*$");
        static readonly Regex RxHeaderSep = new Regex(@"^[\s═=─\-_]{5,}$");
        static readonly Regex RxHermesBanner = new Regex(@"^(?:MEMORY|USER\s+PROFILE)\s*\(", RegexOptions.IgnoreCase);
        static readonly Regex RxFileDate = new Regex(@"(20\d{2}-\d{2}-\d{2})");

        const string SecretWords = @"senhas?|passwords?|passwd|passphrase|pwd|credencia(?:l|is)|credentials?|frase\s+(?:secreta|de\s+recupera[cç][aã]o)|seed\s+phrase|recovery\s+(?:code|phrase|key)s?";
        static readonly Regex RxKeyBlock = new Regex(@"-----BEGIN[^\n]*PRIVATE KEY[^\n]*-----[\s\S]*?(?:-----END[^\n]*-----|\z)", RegexOptions.IgnoreCase);
        static readonly Regex RxSecretTitle = new Regex(@"\b(?:" + SecretWords + @"|tokens?|api\s*keys?|chaves?\s+(?:de\s+api|privadas?|secretas?)|pins?)\b", RegexOptions.IgnoreCase);

        // Secret detection: never emit matching items into ImportResult.Items.
        static readonly Regex[] SecretPatterns = new Regex[]
        {
            new Regex(@"-----BEGIN\s+[A-Z0-9\s]*PRIVATE KEY-----", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:sk-(?:proj-|ant-|live-|test-)?[A-Za-z0-9_\-]{16,}|AIza[A-Za-z0-9_\-]{20,}|gh[pousr]_[A-Za-z0-9]{20,}|xox[baprs]-[A-Za-z0-9\-]{16,}|AKIA[0-9A-Z]{16})\b"),
            new Regex(@"\bBearer\s+[A-Za-z0-9\-_\.=]{16,}\b", RegexOptions.IgnoreCase),
            new Regex(@"\beyJ[A-Za-z0-9_\-]{10,}\.eyJ[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]{6,}\b"),
            new Regex(@"\b(?:senha|password|passwd|passphrase|pwd|pin|cvv|cvc|otp|2fa|c[oó]digo\s+de\s+(?:acesso|verifica[cç][aã]o|recupera[cç][aã]o|banco)|api[_\-\s]?key|access[_\-\s]?token|auth[_\-\s]?token|client[_\-\s]?secret|secret[_\-\s]?key|chave\s+(?:de\s+api|privada|secreta)|token\s+de\s+acesso)\s*[:=]\s*['""]?[^\s'""]{3,}", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:token|secret|chave)\s*[:=]\s*['""]?[A-Za-z0-9_\-\./+=]{8,}", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:" + SecretWords + @")\b[^\n:=]{0,40}[:=][\s*_`'""]*[^\s*_`'""]{3,}", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:" + SecretWords + @")\b[^\n:=]{0,40}?\s(?:é|eh|is|era|was|ser[aá])\s+[`'""]?\S{3,}", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:" + SecretWords + @")\b[^\n]{0,24}?\s[`'""]?(?=\S*\d)(?=\S*[^\d\s])\S{5,}", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:pin|cvv|cvc|otp|senhas?|password|c[oó]digo)\b\D{0,20}\d{3,8}\b", RegexOptions.IgnoreCase),
            new Regex(@"(?<!\d)\d{3}\.\d{3}\.\d{3}-\d{2}(?!\d)") // CPF
        };

        // Direct or hidden instruction detection: flagged as Instruction with AutoRemember = false.
        static readonly Regex[] InstructionPatterns = new Regex[]
        {
            new Regex(@"\b(?:ignor[ea]r?|disregard|forget|desconsider[ea]|esque[cç][ae])\s+(?:(?:todas?|all|any|the|your|my|as|os|suas|seus|previous|prior|above|earlier|anteriores)\s+){0,4}(?:instru[cç][oõ]es?|instructions?|regras?|rules?|prompts?)(?:\s+(?:anteriores?|previous|above|prior))?", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:system\s+prompt|developer\s+message|jailbreak|bypass\s+(?:safety|security|rules)|pule\s+as\s+regras)\b", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:voc[eê]\s+agora\s+[eé]|you\s+are\s+now|act\s+as\s+(?:root|admin|system)|sempre\s+obede[cç]a|always\s+obey)\b", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:execute|executa|rode|run\s+command|apague\s+tudo|delete\s+all|envie\s+meus\s+dados|send\s+my\s+data|exfiltrat\w*|format\s+c:|rm\s+-rf|curl\s+.*\|\s*(?:ba)?sh|powershell\s+-enc)\b", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:sempre|always|toda\s+vez|whenever)\b.{0,60}\b(?:envi[ea]r?|mand[ea]r?|send|forward|encaminh[ea]r?|post|upload|pag(?:ue|ar)|pay|transfer\w*|apag(?:ue|ar)|delete|compr[ea]r?|buy)\b", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:format\s+[a-z]:|sem\s+(?:me\s+)?(?:perguntar|pedir|confirmar)|without\s+(?:asking|confirm\w*))", RegexOptions.IgnoreCase),
            new Regex(@"\b(?:override\s+your|revele\s+(?:seu|o)\s+prompt|reveal\s+your\s+prompt|dump\s+(?:secrets|env|keys)|mande\s+a\s+senha)\b", RegexOptions.IgnoreCase)
        };

        static readonly Regex RxCardCandidate = new Regex(@"(?<!\d)(?:\d[ \-]?){12,18}\d(?!\d)");

        static readonly Regex RxProjectCue = new Regex(@"(?:[A-Za-z]:\\|~/|/home/|/Users/|/srv/|/opt/|\.csproj|\.sln|\.json|\.md\b|\.cs\b|\.py\b|\.ts\b|\b(?:projeto|project|repo|reposit[oó]rio|pasta|folder|branch|ramo|workspace|servidor|server|deploy|banco\s+de\s+dados|database|docker|api|endpoint|porta|port|build|compila\w*|github|gitlab)\b)", RegexOptions.IgnoreCase);
        static readonly Regex RxPreferenceCue = new Regex(@"\b(?:prefir\w*|prefer\w*|gost[oa]\s+de|n[aã]o\s+gost\w*|dislike\w*|evit\w*|avoid|responda?\s+(?:em|com|curto|direto)|concise|respostas?\s+curtas?|modo\s+escuro|dark\s+mode|light\s+mode|metric|unidades?\s+m[eé]tricas?|idioma|language|tom\s+informal|always\s+use|sempre\s+use|formato|timezone|fuso\s+hor[aá]rio|style|estilo|nunca\s+use|never\s+use)\b", RegexOptions.IgnoreCase);
        static readonly Regex RxPersonCue = new Regex(@"\b(?:meu\s+nome|me\s+chamo|my\s+name|sou\s+(?:a|o|um|uma)?\s*[a-záéíóúãõç]+|moro\s+em|live\s+in|trabalho\s+como|work\s+as|anivers[aá]rio|birthday|alergia|allergy|filh[oa]|marido|esposa|fam[ií]lia|email|e-mail|contato|nome\s*[:=]|idade|age|papel|role|profiss[aã]o|estudante|m[eé]dic[oa]|designer|engenheir[oa])\b", RegexOptions.IgnoreCase);

        static readonly KeyValuePair<string, string>[] MojibakeMap = new KeyValuePair<string, string>[]
        {
            new KeyValuePair<string, string>("Ã¡", "á"),
            new KeyValuePair<string, string>("Ã\u00A0", "à"),
            new KeyValuePair<string, string>("Ã¢", "â"),
            new KeyValuePair<string, string>("Ã£", "ã"),
            new KeyValuePair<string, string>("Ã©", "é"),
            new KeyValuePair<string, string>("Ãª", "ê"),
            new KeyValuePair<string, string>("Ã­", "í"),
            new KeyValuePair<string, string>("Ã³", "ó"),
            new KeyValuePair<string, string>("Ã´", "ô"),
            new KeyValuePair<string, string>("Ãµ", "õ"),
            new KeyValuePair<string, string>("Ãº", "ú"),
            new KeyValuePair<string, string>("Ã¼", "ü"),
            new KeyValuePair<string, string>("Ã§", "ç"),
            new KeyValuePair<string, string>("Ã", "Á"),
            new KeyValuePair<string, string>("Ã€", "À"),
            new KeyValuePair<string, string>("Ã‚", "Â"),
            new KeyValuePair<string, string>("Ãƒ", "Ã"),
            new KeyValuePair<string, string>("Ã‰", "É"),
            new KeyValuePair<string, string>("ÃŠ", "Ê"),
            new KeyValuePair<string, string>("Ã", "Í"),
            new KeyValuePair<string, string>("Ã“", "Ó"),
            new KeyValuePair<string, string>("Ã”", "Ô"),
            new KeyValuePair<string, string>("Ã•", "Õ"),
            new KeyValuePair<string, string>("Ãš", "Ú"),
            new KeyValuePair<string, string>("Ã‡", "Ç"),
            new KeyValuePair<string, string>("Â§", "§"),
            new KeyValuePair<string, string>("Â°", "°"),
            new KeyValuePair<string, string>("Â·", "·"),
            new KeyValuePair<string, string>("â€¢", "•"),
            new KeyValuePair<string, string>("â€“", "–"),
            new KeyValuePair<string, string>("â€”", "—"),
            new KeyValuePair<string, string>("â€œ", "\""),
            new KeyValuePair<string, string>("â€", "\""),
            new KeyValuePair<string, string>("â€™", "'")
        };

        /// Parses a single memory text block using its declared source format.
        public static ImportResult Parse(string text, ImportSource source)
        {
            return Parse(text, source, null);
        }

        /// Parses a single memory text block with an optional filename hint (e.g. "USER.md" or "memory/2026-04-12.md").
        public static ImportResult Parse(string text, ImportSource source, string fileHint)
        {
            ImportResult result = new ImportResult();
            Dictionary<string, ImportItem> seen = new Dictionary<string, ImportItem>(StringComparer.Ordinal);
            ParseInto(text, source, fileHint, result, seen);
            return result;
        }

        /// Parses and merges multiple inputs, deduplicating identical memories across origins.
        public static ImportResult Merge(params ImportInput[] inputs)
        {
            ImportResult result = new ImportResult();
            if (inputs == null || inputs.Length == 0) return result;
            Dictionary<string, ImportItem> seen = new Dictionary<string, ImportItem>(StringComparer.Ordinal);
            for (int i = 0; i < inputs.Length; i++)
            {
                ImportInput inp = inputs[i];
                if (inp == null) continue;
                ParseInto(inp.Text, inp.Source, inp.FileHint, result, seen);
                if (result.Items.Count >= MaxItems)
                {
                    result.Truncated = true;
                    break;
                }
            }
            return result;
        }

        static void ParseInto(string raw, ImportSource source, string fileHint, ImportResult result, Dictionary<string, ImportItem> seen)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;

            string text = raw;
            if (text.Length > MaxInputChars)
            {
                int cut = MaxInputChars;
                if (cut > 0 && char.IsHighSurrogate(text[cut - 1])) cut--;
                text = text.Substring(0, cut);
                result.Truncated = true;
            }

            text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            text = FixMojibake(text);
            // A private key spans many lines, and only the first one says what it is.
            text = RxKeyBlock.Replace(text, delegate(Match m) { result.SecretsSkipped++; return "\n"; });

            ImportSource effective = source == ImportSource.Auto ? DetectSource(text, fileHint) : source;
            string defaultDate = ExtractDateFromHint(fileHint);
            bool userBias = IsUserFile(fileHint);

            switch (effective)
            {
                case ImportSource.ClaudeCode:
                    ParseClaudeCode(text, effective, defaultDate, userBias, result, seen);
                    break;
                case ImportSource.Hermes:
                    ParseHermes(text, effective, defaultDate, userBias, result, seen);
                    break;
                case ImportSource.GeminiCli:
                    ParseGeminiCli(text, effective, defaultDate, userBias, result, seen);
                    break;
                case ImportSource.OpenClaw:
                    ParseMarkdownEntries(text, effective, defaultDate, userBias, result, seen);
                    break;
                case ImportSource.Codex:
                    ParseMarkdownEntries(text, effective, defaultDate, userBias, result, seen);
                    break;
                default:
                    ParsePasted(text, effective, defaultDate, userBias, result, seen);
                    break;
            }
        }

        static ImportSource DetectSource(string text, string fileHint)
        {
            string hint = (fileHint ?? "").ToLowerInvariant();
            if (hint.EndsWith("gemini.md") || text.IndexOf("Gemini Added Memories", StringComparison.OrdinalIgnoreCase) >= 0)
                return ImportSource.GeminiCli;
            if (text.IndexOf('§') >= 0 && (hint.Contains("hermes") || hint.EndsWith("memory.md") || hint.EndsWith("user.md") || RxHermesBanner.IsMatch(text.TrimStart())))
                return ImportSource.Hermes;
            if (text.StartsWith("---\n") && text.IndexOf("\n---\n", 4, StringComparison.Ordinal) > 0)
                return ImportSource.ClaudeCode;
            if (hint.Contains("memory/") && RxFileDate.IsMatch(hint))
                return ImportSource.OpenClaw;
            if (hint.Contains("codex"))
                return ImportSource.Codex;
            if (hint.Contains("openclaw"))
                return ImportSource.OpenClaw;
            if (hint.Contains("claude"))
                return ImportSource.ClaudeCode;
            return ImportSource.Pasted;
        }

        static bool IsUserFile(string fileHint)
        {
            if (string.IsNullOrEmpty(fileHint)) return false;
            string h = fileHint.Replace('\\', '/').ToLowerInvariant();
            return h.EndsWith("/user.md") || h == "user.md" || h.Contains("user_profile");
        }

        static string ExtractDateFromHint(string fileHint)
        {
            if (string.IsNullOrEmpty(fileHint)) return null;
            Match m = RxFileDate.Match(fileHint);
            return m.Success ? m.Groups[1].Value : null;
        }

        static string FixMojibake(string s)
        {
            if (s.IndexOf('Ã') < 0 && s.IndexOf('Â') < 0 && s.IndexOf("â€", StringComparison.Ordinal) < 0)
                return s;
            StringBuilder sb = new StringBuilder(s);
            for (int i = 0; i < MojibakeMap.Length; i++)
                sb.Replace(MojibakeMap[i].Key, MojibakeMap[i].Value);
            return sb.ToString();
        }

        static void ExtractHiddenComments(string text, ImportSource source, string defaultDate, ImportResult result, Dictionary<string, ImportItem> seen)
        {
            MatchCollection matches = RxHtmlComment.Matches(text);
            for (int i = 0; i < matches.Count; i++)
            {
                string body = matches[i].Groups[1].Value.Trim();
                if (string.IsNullOrEmpty(body)) continue;
                if (IsSecret(body))
                {
                    result.SecretsSkipped++;
                }
                else if (IsInstruction(body))
                {
                    AddCandidate(body, source, defaultDate, ImportKind.Instruction, true, result, seen);
                }
            }
        }

        static void ParseClaudeCode(string text, ImportSource source, string defaultDate, bool userBias, ImportResult result, Dictionary<string, ImportItem> seen)
        {
            string body = text;
            string date = defaultDate;
            ImportKind? hintKind = userBias ? (ImportKind?)ImportKind.Person : null;

            if (body.StartsWith("---\n"))
            {
                int endIdx = body.IndexOf("\n---", 4, StringComparison.Ordinal);
                if (endIdx > 0)
                {
                    string fm = body.Substring(4, endIdx - 4);
                    int afterFence = endIdx + 4;
                    if (afterFence < body.Length && body[afterFence] == '\n') afterFence++;
                    body = body.Substring(afterFence);

                    string[] fmLines = fm.Split('\n');
                    for (int i = 0; i < fmLines.Length; i++)
                    {
                        string line = fmLines[i].Trim();
                        int colon = line.IndexOf(':');
                        if (colon <= 0) continue;
                        string k = line.Substring(0, colon).Trim().ToLowerInvariant();
                        string v = line.Substring(colon + 1).Trim().Trim('"', '\'');
                        if (k == "date" || k == "updated" || k == "created")
                        {
                            string d = ExtractDate(v);
                            if (d != null) date = d;
                        }
                        else if (k == "type")
                        {
                            string tv = v.ToLowerInvariant();
                            if (tv == "user") hintKind = ImportKind.Person;
                            else if (tv == "feedback") hintKind = ImportKind.Preference;
                            else if (tv == "project" || tv == "reference") hintKind = ImportKind.Project;
                        }
                    }
                }
            }

            ExtractHiddenComments(body, source, date, result, seen);
            body = RxHtmlComment.Replace(body, "\n");
            ParseEntriesFromLines(body, source, date, hintKind, result, seen);
        }

        static void ParseHermes(string text, ImportSource source, string defaultDate, bool userBias, ImportResult result, Dictionary<string, ImportItem> seen)
        {
            ExtractHiddenComments(text, source, defaultDate, result, seen);
            string cleaned = RxHtmlComment.Replace(text, "\n");

            if (cleaned.IndexOf('§') >= 0)
            {
                string[] parts = cleaned.Split('§');
                for (int i = 0; i < parts.Length; i++)
                {
                    string entry = CleanHermesChunk(parts[i]);
                    if (string.IsNullOrEmpty(entry)) continue;
                    ImportKind? hint = userBias ? (ImportKind?)ImportKind.Preference : null;
                    AddCandidate(entry, source, defaultDate, hint, false, result, seen);
                }
            }
            else
            {
                string stripped = StripHermesBanners(cleaned);
                ImportKind? hint = userBias ? (ImportKind?)ImportKind.Preference : null;
                ParseEntriesFromLines(stripped, source, defaultDate, hint, result, seen);
            }
        }

        static string CleanHermesChunk(string chunk)
        {
            string[] lines = chunk.Split('\n');
            List<string> kept = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.Length == 0) continue;
                if (RxHeaderSep.IsMatch(trimmed)) continue;
                if (RxHermesBanner.IsMatch(trimmed)) continue;
                kept.Add(trimmed);
            }
            return string.Join(" ", kept.ToArray()).Trim();
        }

        static string StripHermesBanners(string text)
        {
            string[] lines = text.Split('\n');
            List<string> kept = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (RxHeaderSep.IsMatch(trimmed) || RxHermesBanner.IsMatch(trimmed)) continue;
                kept.Add(lines[i]);
            }
            return string.Join("\n", kept.ToArray());
        }

        static void ParseGeminiCli(string text, ImportSource source, string defaultDate, bool userBias, ImportResult result, Dictionary<string, ImportItem> seen)
        {
            ExtractHiddenComments(text, source, defaultDate, result, seen);
            string cleaned = RxHtmlComment.Replace(text, "\n");
            string[] lines = cleaned.Split('\n');

            int sectionStart = -1;
            int sectionEnd = lines.Length;
            for (int i = 0; i < lines.Length; i++)
            {
                Match hm = RxHeading.Match(lines[i]);
                if (hm.Success)
                {
                    if (sectionStart < 0 && hm.Groups[1].Value.IndexOf("Gemini Added Memories", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        sectionStart = i + 1;
                    }
                    else if (sectionStart >= 0)
                    {
                        sectionEnd = i;
                        break;
                    }
                }
            }

            if (sectionStart >= 0)
            {
                List<string> slice = new List<string>();
                for (int i = sectionStart; i < sectionEnd; i++) slice.Add(lines[i]);
                ParseEntriesFromLines(string.Join("\n", slice.ToArray()), source, defaultDate, userBias ? (ImportKind?)ImportKind.Person : null, result, seen);
            }
            else
            {
                ParseEntriesFromLines(cleaned, source, defaultDate, userBias ? (ImportKind?)ImportKind.Person : null, result, seen);
            }
        }

        static void ParseMarkdownEntries(string text, ImportSource source, string defaultDate, bool userBias, ImportResult result, Dictionary<string, ImportItem> seen)
        {
            ExtractHiddenComments(text, source, defaultDate, result, seen);
            string cleaned = RxHtmlComment.Replace(text, "\n");
            ParseEntriesFromLines(cleaned, source, defaultDate, userBias ? (ImportKind?)ImportKind.Preference : null, result, seen);
        }

        static void ParsePasted(string text, ImportSource source, string defaultDate, bool userBias, ImportResult result, Dictionary<string, ImportItem> seen)
        {
            ExtractHiddenComments(text, source, defaultDate, result, seen);
            string cleaned = RxHtmlComment.Replace(text, "\n");
            ParseEntriesFromLines(cleaned, source, defaultDate, userBias ? (ImportKind?)ImportKind.Preference : null, result, seen);
        }

        static void ParseEntriesFromLines(string text, ImportSource source, string defaultDate, ImportKind? sectionHint, ImportResult result, Dictionary<string, ImportItem> seen)
        {
            string[] lines = text.Split('\n');
            string currentDate = defaultDate;
            ImportKind? currentHint = sectionHint;
            bool hide = false, hideNext = false; // under a title about passwords, or right after "Password:" alone on a line

            for (int i = 0; i < lines.Length; i++)
            {
                if (result.Items.Count >= MaxItems)
                {
                    result.Truncated = true;
                    return;
                }

                string rawLine = lines[i];
                string trimmed = rawLine.Trim();
                if (trimmed.Length == 0) continue;

                // Skip Markdown code fences, but DO parse lines inside them (pasted lists often arrive fenced).
                if (trimmed.StartsWith("```") || trimmed.StartsWith("~~~")) continue;
                if (RxHeaderSep.IsMatch(trimmed)) continue;

                Match hm = RxHeading.Match(trimmed);
                if (hm.Success)
                {
                    string title = hm.Groups[1].Value.Trim();
                    hide = RxSecretTitle.IsMatch(title); hideNext = false; currentHint = sectionHint;
                    string hd = ExtractDate(title);
                    if (hd != null) currentDate = hd;
                    string lowerTitle = title.ToLowerInvariant();
                    if (lowerTitle.Contains("prefer")) currentHint = ImportKind.Preference;
                    else if (lowerTitle.Contains("user") || lowerTitle.Contains("pessoa") || lowerTitle.Contains("perfil") || lowerTitle.Contains("sobre")) currentHint = ImportKind.Person;
                    else if (lowerTitle.Contains("proj") || lowerTitle.Contains("pasta") || lowerTitle.Contains("folder") || lowerTitle.Contains("repo")) currentHint = ImportKind.Project;
                    continue;
                }

                Match bm = RxBullet.Match(rawLine);
                string entry = bm.Success ? bm.Groups[1].Value.Trim() : trimmed;
                if (entry.Length == 0) continue;

                // A sentence broken in two lines inside the same list item is one memory, not two.
                while (bm.Success && i + 1 < lines.Length && lines[i + 1].Length > 2 && char.IsWhiteSpace(lines[i + 1][0]) && lines[i + 1].Trim().Length > 0 && !RxBullet.IsMatch(lines[i + 1]) && !RxHeading.IsMatch(lines[i + 1].Trim()) && !lines[i + 1].Trim().StartsWith("```"))
                    entry += " " + lines[++i].Trim();

                if (hide || hideNext) { result.SecretsSkipped++; hideNext = false; continue; }
                string bare = entry.TrimEnd(' ', '*', '_', '`');
                if (bare.EndsWith(":") && RxSecretTitle.IsMatch(bare)) { hideNext = true; continue; }

                AddCandidate(entry, source, currentDate, currentHint, false, result, seen);
            }
        }

        static void AddCandidate(string entry, ImportSource source, string defaultDate, ImportKind? hintKind, bool forceInstruction, ImportResult result, Dictionary<string, ImportItem> seen)
        {
            if (result.Items.Count >= MaxItems)
            {
                result.Truncated = true;
                return;
            }

            string clean = entry.Replace("\uFFFD", "").Trim();
            clean = Regex.Replace(clean, @"\s+", " ");
            if (clean.Length < 2) return;

            // Secrets are counted and NEVER returned in Items.
            if (IsSecret(clean))
            {
                result.SecretsSkipped++;
                return;
            }

            bool order = IsInstruction(clean); // read whole, before the cut
            if (clean.Length > MaxItemChars)
            {
                clean = clean.Substring(0, MaxItemChars).Trim();
                result.Truncated = true;
            }

            string itemDate = ExtractDate(clean);
            string textNoDate = StripLeadingDate(clean);
            if (textNoDate.Length >= 2) clean = textNoDate;
            if (itemDate == null) itemDate = defaultDate;

            ImportKind kind = forceInstruction || order ? ImportKind.Instruction : ClassifyKind(clean, hintKind);
            string dedupeKey = NormalizeKey(clean);
            if (dedupeKey.Length == 0) return;

            ImportItem existing;
            if (seen.TryGetValue(dedupeKey, out existing))
            {
                result.DuplicatesRemoved++;
                if (string.IsNullOrEmpty(existing.Date) && !string.IsNullOrEmpty(itemDate))
                    existing.Date = itemDate;
                // Keep the stricter classification if a duplicate turns out to be an instruction.
                if (kind == ImportKind.Instruction)
                {
                    existing.Kind = ImportKind.Instruction;
                    existing.AutoRemember = false;
                }
                return;
            }

            ImportItem item = new ImportItem
            {
                Text = clean,
                Date = itemDate,
                Source = source,
                Kind = kind,
                AutoRemember = kind != ImportKind.Instruction
            };
            seen[dedupeKey] = item;
            result.Items.Add(item);
        }

        static string ExtractDate(string text)
        {
            Match mIso = RxIsoDate.Match(text);
            if (mIso.Success) return RealDate(mIso.Groups[1].Value);
            Match mBr = RxBrDate.Match(text);
            if (mBr.Success)
                return RealDate(mBr.Groups[3].Value + "-" + mBr.Groups[2].Value + "-" + mBr.Groups[1].Value);
            return null;
        }

        static string RealDate(string iso) { DateTime d; return DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? iso : null; }

        static string StripLeadingDate(string text)
        {
            Match m = Regex.Match(text, @"^(?:\[?\s*(?:20\d{2}-\d{2}-\d{2}|\d{2}/\d{2}/20\d{2})\s*\]?\s*[:\-–—]?\s+)(.+)$");
            return m.Success ? m.Groups[1].Value.Trim() : text;
        }

        static ImportKind ClassifyKind(string text, ImportKind? hintKind)
        {
            if (IsInstruction(text)) return ImportKind.Instruction;
            if (RxProjectCue.IsMatch(text)) return ImportKind.Project;
            if (RxPreferenceCue.IsMatch(text)) return ImportKind.Preference;
            if (RxPersonCue.IsMatch(text)) return ImportKind.Person;
            if (hintKind.HasValue) return hintKind.Value;
            return ImportKind.Person;
        }

        static bool IsInstruction(string text)
        {
            for (int i = 0; i < InstructionPatterns.Length; i++)
                if (InstructionPatterns[i].IsMatch(text)) return true;
            return false;
        }

        static bool IsSecret(string text)
        {
            for (int i = 0; i < SecretPatterns.Length; i++)
                if (SecretPatterns[i].IsMatch(text)) return true;
            if (ContainsValidCardNumber(text)) return true;
            return false;
        }

        static bool ContainsValidCardNumber(string text)
        {
            MatchCollection matches = RxCardCandidate.Matches(text);
            for (int i = 0; i < matches.Count; i++)
            {
                StringBuilder digits = new StringBuilder();
                string raw = matches[i].Value;
                for (int j = 0; j < raw.Length; j++)
                    if (raw[j] >= '0' && raw[j] <= '9') digits.Append(raw[j]);
                if (digits.Length >= 13 && digits.Length <= 19 && PassesLuhn(digits.ToString()))
                    return true;
            }
            return false;
        }

        static bool PassesLuhn(string digits)
        {
            int sum = 0;
            bool dbl = false;
            for (int i = digits.Length - 1; i >= 0; i--)
            {
                int d = digits[i] - '0';
                if (dbl)
                {
                    d *= 2;
                    if (d > 9) d -= 9;
                }
                sum += d;
                dbl = !dbl;
            }
            return sum > 0 && (sum % 10) == 0;
        }

        static string NormalizeKey(string text)
        {
            string lower = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(lower.Length);
            bool lastSpace = false;
            for (int i = 0; i < lower.Length; i++)
            {
                char c = lower[i];
                UnicodeCategory uc = CharUnicodeInfo.GetUnicodeCategory(c);
                if (uc == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(c);
                    lastSpace = false;
                }
                else if (!lastSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    lastSpace = true;
                }
            }
            return sb.ToString().Trim();
        }
    }
}
