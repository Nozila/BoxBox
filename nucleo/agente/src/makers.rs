//! Who makes the AIs and how each one is spoken to: Maker, Thinker and Other of src/Models.cs, and the form of Gemini of src/Ai.cs.
//! Here is only what is said and what is understood; the key and the network are of whoever calls.
use crate::bill::Usage;
use crate::json::{quoted, Json};
use crate::mind::schema;
use crate::quota::{inside, Fail, Now};
use crate::relief::Ask;
use crate::rx::{group, rx};

/// The one of this computer that Box Box takes care of.
pub const OWN: &str = "own";
pub const GEMINI: &str = "gemini";

/// The order in which Gemini tries its models when none was chosen: for what is written line by line, and for a form.
pub const QUICK: [&str; 3] = ["gemini-3.5-flash-lite", "gemini-helium", "gemini-3.8-flash"];
pub const SMART: [&str; 3] = ["gemini-helium", "gemini-3.8-flash", "gemini-3.5-flash-lite"];

#[derive(Debug, PartialEq, Eq)]
pub struct Maker {
    pub id: &'static str,
    pub name: &'static str,
    pub home: &'static str,
    /// It runs in this computer.
    pub local: bool,
}

const fn maker(id: &'static str, name: &'static str, home: &'static str, local: bool) -> Maker {
    Maker { id, name, home, local }
}

pub const ALL: [Maker; 10] = [
    maker(GEMINI, "Google Gemini", "https://generativelanguage.googleapis.com/v1beta/", false),
    maker(OWN, "Direto no seu computador", "", true),
    maker("openrouter", "OpenRouter", "https://openrouter.ai/api/v1/", false),
    maker("openai", "OpenAI", "https://api.openai.com/v1/", false),
    maker("groq", "Groq", "https://api.groq.com/openai/v1/", false),
    maker("opencode", "OpenCode Zen", "https://opencode.ai/inference/openai/v1/", false),
    maker("opencode-go", "OpenCode Go", "https://opencode.ai/inference/go/openai/v1/", false),
    maker("ollama", "Ollama", "http://localhost:11434/v1/", true),
    maker("lmstudio", "LM Studio", "http://localhost:1234/v1/", true),
    maker("other", "Outro endereço", "", false),
];

pub fn get(id: &str) -> Option<&'static Maker> {
    ALL.iter().find(|m| m.id == id)
}

/// Each service writes its keys in its own way: the key of one in the place of another is seen at once.
pub fn odd(id: &str, key: &str) -> bool {
    let from = match id {
        "openrouter" => "sk-or-",
        "groq" => "gsk_",
        "openai" => "sk-",
        _ => return false,
    };
    !key.starts_with(from) || id == "openai" && key.starts_with("sk-or-")
}

/// Not all of them know everything: what one refuses is asked again without it.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq)]
pub struct How {
    /// The form is told in words.
    pub plain: bool,
    /// How much to think is not said.
    pub bare: bool,
}

/// Where the question goes, and what it says. `picture` writes one in base 64.
pub fn question(maker: &Maker, model: &str, q: &Ask, how: How, picture: &dyn Fn(&[u8]) -> String) -> (&'static str, String) {
    if maker.id == GEMINI { ("interactions", gemini(model, q, how, picture)) } else { ("chat/completions", open(maker, model, q, how, picture)) }
}

fn open(maker: &Maker, model: &str, q: &Ask, how: How, picture: &dyn Fn(&[u8]) -> String) -> String {
    let (mut system, mut form) = (q.system.to_owned(), String::new());
    match q.shape.map(schema) {
        Some(s) if how.plain => system.push_str(&format!("\nResponda só com um objeto JSON que siga este esquema, sem mais nada: {s}")),
        Some(s) => form = format!(",\"response_format\":{{\"type\":\"json_schema\",\"json_schema\":{{\"name\":\"resposta\",\"schema\":{s}}}}}"),
        None => {}
    }
    let user = match q.picture {
        Some(p) => format!("[{{\"type\":\"text\",\"text\":{}}},{{\"type\":\"image_url\",\"image_url\":{{\"url\":\"data:image/png;base64,{}\"}}}}]", quoted(q.user), picture(p)),
        None => quoted(q.user),
    };
    let most = if maker.id == "openai" { "max_completion_tokens" } else { "max_tokens" };
    // Those that think before answering spend part of it on that.
    format!(
        "{{\"model\":{},\"messages\":[{{\"role\":\"system\",\"content\":{}}},{{\"role\":\"user\",\"content\":{user}}}],\"{most}\":{}{form}}}",
        quoted(model),
        quoted(&system),
        q.most + 2500
    )
}

fn gemini(model: &str, q: &Ask, how: How, picture: &dyn Fn(&[u8]) -> String) -> String {
    let image = q.picture.map(|p| format!(",{{\"type\":\"image\",\"mime_type\":\"image/png\",\"data\":\"{}\"}}", picture(p))).unwrap_or_default();
    let form = q.shape.map(|s| format!(",\"response_format\":{{\"type\":\"text\",\"mime_type\":\"application/json\",\"schema\":{}}}", schema(s))).unwrap_or_default();
    let tools = if q.web { ",\"tools\":[{\"type\":\"google_search\"}]" } else { "" };
    let level = if how.bare { String::new() } else { format!(",\"thinking_level\":\"{}\"", if model == "gemini-3.8-flash" { "low" } else { "minimal" }) };
    // The service is asked not to store it.
    format!(
        "{{\"model\":{},\"store\":false,\"input\":[{{\"type\":\"text\",\"text\":{}}}{image}],\"system_instruction\":{}{form}{tools},\"generation_config\":{{\"max_output_tokens\":{}{level}}}}}",
        quoted(model),
        quoted(q.user),
        quoted(q.system),
        q.most
    )
}

/// What it answered, and how much that took.
pub fn answer(maker: &Maker, body: &str, now: Now) -> Result<(String, Usage), Fail> {
    let odd = || Fail::new(-2);
    let all = Json::read(body).ok_or_else(odd)?;
    let text = if maker.id == GEMINI {
        let steps = all.get("steps").map(Json::list).unwrap_or_default().iter().filter(|s| s.text("type") == "model_output");
        let parts = steps.flat_map(|s| s.get("content").map(Json::list).unwrap_or_default()).filter(|c| c.text("type") == "text");
        parts.filter_map(|c| c.get("text")?.str()).collect::<String>()
    } else {
        if let Some(no) = inside(maker.id, &all, now) {
            return Err(no);
        }
        let first = all.get("choices").and_then(|c| c.list().first()).ok_or_else(odd)?;
        first.get("message").and_then(|m| m.get("content")).and_then(Json::str).unwrap_or("").to_owned()
    };
    let text = rx!(r"(?s)<think>.*?(?:</think>|$)").swap(&text, "").trim().to_owned();
    if text.is_empty() {
        return Err(odd());
    }
    Ok((text, Usage::read(maker.id, all.get("usage"))))
}

/// How whoever searches is asked. `today` is the day and the hour, in words.
pub fn seeker(today: &str, english: bool) -> String {
    format!("Hoje é {today}. Responda em {}, em até 85 palavras, com os fatos, números e datas da busca, sem markdown.", if english { "inglês" } else { "português do Brasil" })
}

/// The pages that Google itself cited, and not the ones that the model may have written.
pub fn pages(body: &str) -> Vec<(String, String)> {
    let Some(all) = Json::read(body) else { return Vec::new() };
    let list = |j: &Json, name: &str| j.get(name).map(Json::list).unwrap_or_default().to_vec();
    let mut l: Vec<(String, String)> = Vec::new();
    for note in list(&all, "steps").iter().flat_map(|s| list(s, "content")).flat_map(|c| list(&c, "annotations")) {
        let (url, title) = (note.text("url"), note.text("title"));
        if url.is_empty() || note.text("type") != "url_citation" {
            continue;
        }
        let host = || rx!(r"^https?://(?:www\.)?([^/?#:@\s]+)(?:[/?#:].*)?$").caps(&url).map_or_else(|| "fonte".to_owned(), |m| group(&m, 1).to_owned());
        let title = if title.trim().is_empty() { host() } else { title.trim().to_owned() };
        if !l.iter().any(|x| x.0 == title) {
            l.push((title, url));
        }
    }
    l
}

#[cfg(test)]
mod tests {
    use super::*;

    const NOW: Now = Now { here: 0, utc: 0 };

    fn asks(shape: Option<&'static str>, picture: Option<&'static [u8]>) -> Ask<'static> {
        Ask { system: "regras", user: "a \"tela\"", shape, picture, most: 700, web: false }
    }

    fn body(id: &str, q: &Ask, how: How) -> Json {
        Json::read(&question(get(id).expect("a maker"), "lua", q, how, &|_| "Zm9v".to_owned()).1).expect("JSON")
    }

    #[test]
    fn each_one_is_asked_in_its_own_form() {
        let q = asks(Some("numero:integer"), Some(b"foo"));
        let b = body("openai", &q, How::default());
        assert_eq!((b.count("max_completion_tokens"), b.count("max_tokens"), b.get("response_format").is_some()), (3200, 0, true));
        let user = b.get("messages").and_then(|m| m.list().last()).and_then(|m| m.get("content")).expect("a message").list().to_vec();
        assert_eq!((user[0].text("text").as_str(), user[1].text("type").as_str()), ("a \"tela\"", "image_url"));
        let b = body("groq", &q, How { plain: true, bare: false });
        assert!(b.get("response_format").is_none() && b.write().contains("siga este esquema"));
        let b = body("gemini", &q, How::default());
        assert_eq!((b.flag("store"), b.text("system_instruction").as_str()), (Some(false), "regras"));
        assert_eq!(b.get("input").map(|i| i.list()[1].text("data")).as_deref(), Some("Zm9v"));
        assert!(b.write().contains("thinking_level") && !body("gemini", &q, How { plain: false, bare: true }).write().contains("thinking_level"));
        let plain = body("gemini", &asks(None, None), How::default()).write();
        assert!(!plain.contains("response_format") && !plain.contains("google_search"));
        let b = body("gemini", &Ask { web: true, ..asks(None, None) }, How::default());
        assert_eq!(b.get("tools").map(|t| t.list()[0].text("type")).as_deref(), Some("google_search"));
    }

    #[test]
    fn the_pages_are_the_ones_that_were_cited() {
        let l = pages(r#"{"steps":[{"type":"model_output","content":[{"type":"text","text":"Oi. https://inventada.com","annotations":[
            {"type":"url_citation","url":"https://exemplo.com/a","title":"exemplo.com"},{"type":"url_citation","url":"https://exemplo.com/b","title":"exemplo.com"},
            {"type":"url_citation","url":"https://www.lua-torta.com/x?y=1"},{"type":"url_citation","title":"sem lugar"},{"type":"outra","url":"https://outra.com"}]}]}]}"#);
        assert_eq!(l, [("exemplo.com".to_owned(), "https://exemplo.com/a".to_owned()), ("lua-torta.com".to_owned(), "https://www.lua-torta.com/x?y=1".to_owned())]);
        assert!(pages("").is_empty() && pages("{}").is_empty() && seeker("hoje", true).contains("em inglês"));
    }

    #[test]
    fn each_answer_is_understood() {
        let of = |id: &str, s: &str| answer(get(id).expect("a maker"), s, NOW);
        let got = of("groq", r#"{"choices":[{"message":{"content":"<think>hm</think> oi"}}],"usage":{"prompt_tokens":7,"completion_tokens":2}}"#);
        assert_eq!(got, Ok(("oi".to_owned(), Usage { read: Some(7), wrote: Some(2), cost: None })));
        let got = of("gemini", r#"{"steps":[{"type":"thought","content":[{"type":"text","text":"x"}]},{"type":"model_output","content":[{"type":"text","text":"o"},{"type":"text","text":"i"}]}]}"#);
        assert_eq!(got, Ok(("oi".to_owned(), Usage::default())));
        for s in ["", "[]", "{}", r#"{"choices":[]}"#, r#"{"choices":[{"message":{"content":"<think>sem fim"}}]}"#] {
            assert_eq!(of("groq", s).map_err(|e| e.code), Err(-2), "{s}");
        }
        assert_eq!(of("openrouter", r#"{"error":{"code":429,"message":"free-models-per-day"}}"#).map_err(|e| e.why()), Err("day"));
        assert!(odd("groq", "sk-x") && odd("openai", "sk-or-x") && !odd("openai", "sk-x") && !odd("other", "x"));
    }
}
