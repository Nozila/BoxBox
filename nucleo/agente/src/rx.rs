//! The regular expressions of the C#, with the meaning they have there. See `boxbox_guarda::text` for the differences.
use boxbox_guarda::text::seen;
use fancy_regex::Regex;

/// What .NET calls a letter of a word.
const WORD: &str = r"\p{L}\p{Mn}\p{Nd}\p{Pc}";

pub(crate) type Captures<'t> = fancy_regex::Captures<'t, str>;

pub(crate) struct Rx(Regex);

/// An expression that is always the same is built once. The test below finds all of them in the source and builds them.
macro_rules! rx {
    ($p:literal) => {{
        static R: std::sync::LazyLock<$crate::rx::Rx> = std::sync::LazyLock::new(|| $crate::rx::Rx::new($p));
        &*R
    }};
}
pub(crate) use rx;

/// Text from outside inside an expression.
pub(crate) fn escape(s: &str) -> String {
    fancy_regex::escape(s).into_owned()
}

/// `\w` counts what .NET counts, and `$` also accepts a last line break, unless it is the one of each line.
fn meaning(p: &str) -> String {
    let lines = p.starts_with("(?m)");
    let (mut out, mut class, mut chars) = (String::with_capacity(p.len() + 32), false, p.chars());
    while let Some(c) = chars.next() {
        match c {
            '\\' => match chars.next() {
                Some('w') if class => out.push_str(WORD),
                Some('w') => out.push_str(&format!("[{WORD}]")),
                Some('W') if !class => out.push_str(&format!("[^{WORD}]")),
                Some(other) => out.extend(['\\', other]),
                None => out.push('\\'),
            },
            '$' if !class && !lines => out.push_str(r"(?:\n?\z)"),
            _ => {
                class = c == '[' || class && c != ']';
                out.push(c);
            }
        }
    }
    out
}

impl Rx {
    /// Only for expressions written in this crate; what comes from outside goes through [`escape`].
    pub(crate) fn new(p: &str) -> Rx {
        Rx(Regex::new(&meaning(p)).expect("expression of this crate"))
    }

    pub(crate) fn hit(&self, s: &str) -> bool {
        self.0.is_match(seen(s).as_ref()).unwrap_or(false)
    }

    /// The groups are pieces of the text as it came, so this one does not go through `seen`.
    pub(crate) fn caps<'t>(&self, s: &'t str) -> Option<Captures<'t>> {
        self.0.captures(s).ok().flatten()
    }

    /// The first one from here on, that still sees what is before.
    pub(crate) fn after<'t>(&self, s: &'t str, at: usize) -> Option<Captures<'t>> {
        self.0.captures_from_pos(s, at).ok().flatten()
    }

    pub(crate) fn all<'t>(&self, s: &'t str) -> Vec<Captures<'t>> {
        self.0.captures_iter(s).map_while(Result::ok).collect()
    }

    pub(crate) fn swap(&self, s: &str, by: &str) -> String {
        self.0.replace_all(s, fancy_regex::NoExpand(by)).into_owned()
    }

    /// The pieces between the matches, like `Regex.Split` without groups.
    /// Each one by what is made of it.
    pub(crate) fn change(&self, s: &str, by: impl Fn(&Captures) -> String) -> String {
        let (mut out, mut from) = (String::new(), 0);
        for c in self.all(s) {
            if let Some(m) = c.get(0) {
                out += &s[from..m.start()];
                out += &by(&c);
                from = m.end();
            }
        }
        out + &s[from..]
    }

    pub(crate) fn split<'t>(&self, s: &'t str) -> Vec<&'t str> {
        let (mut out, mut at) = (Vec::new(), 0);
        for m in self.all(s).iter().filter_map(|c| c.get(0)) {
            out.push(&s[at..m.start()]);
            at = m.end();
        }
        out.push(&s[at..]);
        out
    }
}

/// The text of a group, "" when it took no part.
pub(crate) fn group<'t>(c: &Captures<'t>, i: usize) -> &'t str {
    c.get(i).map_or("", |m| m.as_str())
}

#[cfg(test)]
mod tests {
    use super::*;

    /// Most are only used on the way to some answer, and one that cannot be built would only show there.
    #[test]
    fn every_expression_is_built() {
        let all = [
            include_str!("agent.rs"),
            include_str!("aim.rs"),
            include_str!("amid.rs"),
            include_str!("deed.rs"),
            include_str!("dross.rs"),
            include_str!("guide.rs"),
            include_str!("haste.rs"),
            include_str!("lesson.rs"),
            include_str!("vigil.rs"),
            include_str!("which.rs"),
            include_str!("compass.rs"),
            include_str!("yonder.rs"),
            include_str!("counsel.rs"),
            include_str!("knobs.rs"),
            include_str!("lite.rs"),
            include_str!("moments.rs"),
            include_str!("own.rs"),
            include_str!("played.rs"),
            include_str!("stores.rs"),
            include_str!("term.rs"),
            include_str!("kit.rs"),
            include_str!("gifts.rs"),
            include_str!("cells.rs"),
            include_str!("craft.rs"),
            include_str!("cook.rs"),
            include_str!("crossed.rs"),
            include_str!("deck.rs"),
            include_str!("english.rs"),
            include_str!("proof.rs"),
            include_str!("shelf.rs"),
            include_str!("tools.rs"),
            include_str!("anatomy.rs"),
            include_str!("apps.rs"),
            include_str!("artist.rs"),
            include_str!("grain.rs"),
            include_str!("hands.rs"),
            include_str!("checks.rs"),
            include_str!("chat.rs"),
            include_str!("clock.rs"),
            include_str!("collage.rs"),
            include_str!("course.rs"),
            include_str!("cutout.rs"),
            include_str!("detour.rs"),
            include_str!("diary.rs"),
            include_str!("direct.rs"),
            include_str!("done.rs"),
            include_str!("flair.rs"),
            include_str!("focus.rs"),
            include_str!("form.rs"),
            include_str!("hope.rs"),
            include_str!("inquiry.rs"),
            include_str!("landed.rs"),
            include_str!("tasks.rs"),
            include_str!("goals.rs"),
            include_str!("facts.rs"),
            include_str!("counted.rs"),
            include_str!("keen.rs"),
            include_str!("rather.rs"),
            include_str!("lab.rs"),
            include_str!("lists.rs"),
            include_str!("makers.rs"),
            include_str!("mcp.rs"),
            include_str!("method.rs"),
            include_str!("mind.rs"),
            include_str!("money.rs"),
            include_str!("native.rs"),
            include_str!("near.rs"),
            include_str!("papers.rs"),
            include_str!("parts.rs"),
            include_str!("peek.rs"),
            include_str!("places.rs"),
            include_str!("porter.rs"),
            include_str!("preview.rs"),
            include_str!("proofs.rs"),
            include_str!("quota.rs"),
            include_str!("ranks.rs"),
            include_str!("recall.rs"),
            include_str!("redraw.rs"),
            include_str!("reflex.rs"),
            include_str!("relief.rs"),
            include_str!("retouch.rs"),
            include_str!("routine.rs"),
            include_str!("runner.rs"),
            include_str!("shapes.rs"),
            include_str!("sight.rs"),
            include_str!("steps.rs"),
            include_str!("strokes.rs"),
            include_str!("sums.rs"),
            include_str!("svg.rs"),
            include_str!("past.rs"),
            include_str!("refusal.rs"),
            include_str!("sequel.rs"),
            include_str!("talk.rs"),
            include_str!("topics.rs"),
            include_str!("twice.rs"),
            include_str!("veil.rs"),
            include_str!("vista.rs"),
            include_str!("voice.rs"),
        ];
        let (mut built, mut wrong) = (0, Vec::new());
        for source in all {
            for piece in source.split("rx!(").skip(1) {
                let hashes = piece.trim_start().trim_start_matches('r');
                let (open, close) = if hashes.starts_with('#') { ("#\"", "\"#") } else { ("\"", "\"") };
                let body = hashes.strip_prefix(open).and_then(|b| b.split_once(close)).expect("a literal").0;
                built += 1;
                if let Err(e) = Regex::new(&meaning(body)) {
                    wrong.push(format!("{body}: {e}"));
                }
            }
        }
        assert!(built > 60 && wrong.is_empty(), "{built} built, wrong:\n{}", wrong.join("\n"));
    }

    #[test]
    fn means_what_dotnet_means() {
        assert!(rx!("^ok$").hit("ok\n") && !rx!("^ok$").hit("ok\n\n"));
        assert!(rx!(r"(?m)^b\s*$").hit("a\nb\nc"));
        assert!(rx!(r"\bpagar").hit("\u{1D431}pagar") && !rx!(r"(?<![\w])b").hit("ab"));
        assert_eq!(rx!(r"\s*;\s*").split("a ; b;c"), ["a", "b", "c"]);
        assert_eq!(rx!("a").swap("banana", "$1"), "b$1n$1n$1");
    }
}
