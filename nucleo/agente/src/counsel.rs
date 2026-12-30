//! What is worth changing in this computer, out of what was measured in it while games were open: src/Sommelier.cs. It has no way of
//! changing anything: undervolt and overclock always end in the hands of the person.
use crate::clock::Moment;
use crate::lang::t;
use crate::played::{hours, Ended};
use crate::rx::rx;
use crate::tr;
use boxbox_guarda::text::plain;

/// `Sommelier.Asked`.
pub fn asked(what: &str) -> bool {
    let s = plain(what);
    if rx!(r"\b(?:o que e|oq e|como funciona|significa)\b").hit(&s) {
        return false;
    }
    rx!(r"\b(?:undervolt|undervolting|overclock|overclocking|curve optimizer|pasta termica)\b").hit(&s) && !rx!(r"\b(?:desliga|desligar|liga|ligar|tira|tirar)\b").hit(&s)
        || rx!(r"\b(?:conselho|conselhos|sommelier|dica|dicas)\b.*\b(?:hardware|pc|notebook|computador|placa|processador)\b").hit(&s)
        || rx!(r"\b(?:o que|oq|que)\b.*\b(?:da para|da pra|posso|consigo|vale)\b.*\b(?:melhorar|customizar|personalizar|ajustar|otimizar|trocar)\b.*\b(?:hardware|pc|notebook|computador|placa|processador)\b").hit(&s)
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum System {
    Windows,
    Linux,
    Mac,
}

/// The parts of this computer, and what was measured with them.
#[derive(Debug, Clone)]
pub struct Rig {
    pub system: System,
    pub cpu: String,
    pub gpu: String,
    pub laptop: bool,
    /// The memory of the whole computer, in bytes.
    pub memory: u64,
}

/// Hours of play before anything is recommended.
const ENOUGH: f64 = 1.0;

struct Tip {
    weight: i32,
    kind: &'static str,
    title: String,
    what: String,
    proof: String,
    gain: String,
    risk: String,
    undo: String,
}

/// What was measured in the last 45 days, each match by how long it was.
#[derive(Debug, Default)]
struct Seen {
    hours: f64,
    matches: usize,
    gpu: Option<f64>,
    cpu: Option<f64>,
    short: Option<f64>,
    cpu_temp: Option<f64>,
    gpu_temp: Option<f64>,
    watts: Option<f64>,
    falls: usize,
}

fn percent(v: f64) -> String {
    format!("{}%", (v * 100.0).round())
}

/// `started`: when this computer was turned on. A match that nobody closed, from before that, is one that the computer did not survive.
fn seen(l: &[Ended], now: Moment, started: Option<Moment>) -> Seen {
    let ago = |days: i64, w: Option<Moment>| w.is_some_and(|w| w > now.plus(-days * 86_400) && w <= now.plus(86_400));
    let whole: Vec<&Ended> = l.iter().filter(|m| m.seconds >= 300.0 && ago(45, m.when)).collect();
    let mean = |i: usize| {
        let (sum, of) = whole.iter().filter_map(|m| m.parts[i].map(|v| (v * m.seconds, m.seconds))).fold((0.0, 0.0), |a, b| (a.0 + b.0, a.1 + b.1));
        (of > 0.0).then_some(sum / of)
    };
    let fell = |m: &&Ended| m.cut && ago(30, m.last) && started.zip(m.last).is_some_and(|(s, l)| l < s);
    Seen { hours: whole.iter().map(|m| m.seconds).sum::<f64>() / 3600.0, matches: whole.len(), gpu: mean(0), cpu: mean(1), short: mean(2), cpu_temp: mean(3), gpu_temp: mean(4), watts: mean(5), falls: l.iter().filter(fell).count() }
}

fn maker(gpu: &str) -> &'static str {
    let g = gpu.to_lowercase();
    if rx!(r"nvidia|geforce|quadro|\brtx\b|\bgtx\b").hit(&g) {
        "nvidia"
    } else if rx!(r"\bamd\b|radeon|\bati\b").hit(&g) {
        "amd"
    } else if g.contains("intel") {
        "intel"
    } else if g.contains("apple") {
        "apple"
    } else {
        ""
    }
}

fn tips(r: &Rig, s: &Seen) -> Vec<Tip> {
    let mut l = Vec::new();
    let span = tr!("{} em {}", hours((s.hours * 60.0).round() as u64), if s.matches == 1 { t("1 partida") } else { tr!("{} partidas", s.matches) });
    let (gpu, cpu, enough, card) = (s.gpu.unwrap_or(0.0), s.cpu.unwrap_or(0.0), s.hours >= ENOUGH, maker(&r.gpu));
    let calm = s.falls == 0;
    // One rule above all the others: with the computer falling, moving a voltage or a clock would only hide the reason.
    if !calm {
        l.push(Tip {
            weight: 96,
            kind: "wait",
            title: t("Undervolt e overclock: ainda não"),
            what: t("Com quedas sem explicação, mexer em voltagem ou clock confunde a causa. Resolva isso antes, um passo de cada vez."),
            proof: tr!("O computador desligou ou reiniciou no meio de {} nos últimos 30 dias.", if s.falls == 1 { t("1 partida") } else { tr!("{} partidas", s.falls) }),
            gain: t("Nenhum por enquanto. Volto a sugerir com 30 dias sem queda."),
            risk: String::new(),
            undo: String::new(),
        });
    }
    let load = || {
        let heat = s.gpu_temp.map_or_else(String::new, |v| tr!(", com média de {} °C", v.round()));
        let watts = s.watts.map_or_else(String::new, |v| tr!(" e {} W", v.round()));
        tr!("A placa ficou no limite em {} do tempo{}{}, em {}.", percent(gpu), heat, watts, span)
    };
    if calm && enough && matches!(card, "nvidia" | "amd" | "intel") && (gpu >= 0.3 || s.gpu_temp.is_some_and(|v| v >= 78.0)) {
        let what = match (card, r.system) {
            ("nvidia", System::Windows) => t("No Box Box com janela, em Desempenho, Encontrar o ponto ideal sobe a curva aos poucos, para no primeiro erro e recua com folga. Feche o jogo antes."),
            ("amd", System::Windows) => t("No AMD Software, em Desempenho, Ajuste: baixe a voltagem de 25 em 25 mV e jogue uma hora a cada passo. No primeiro erro, volte dois passos."),
            ("nvidia", _) => t("O driver da NVIDIA no Linux não baixa a voltagem direto. O programa LACT limita o clock e sobe a curva, que dá no mesmo: suba de 25 em 25 MHz e jogue uma hora a cada passo. No primeiro erro, volte dois passos."),
            ("amd", _) => t("No programa LACT ou CoreCtrl, baixe a voltagem de 25 em 25 mV e jogue uma hora a cada passo. No primeiro erro, volte dois passos."),
            (_, System::Windows) => t("No programa de gráficos da Intel, em Desempenho, suba o limite de potência aos poucos e grave um benchmark a cada passo."),
            _ => t("No programa LACT, suba o limite de potência aos poucos e compare o jogo antes e depois, no mesmo lugar."),
        };
        let intel = card == "intel";
        l.push(Tip {
            weight: if gpu >= 0.5 { 82 } else { 60 },
            kind: "try",
            title: t(if intel { "Limite de potência da placa Intel" } else { "Undervolt da placa de vídeo" }),
            what,
            proof: load(),
            gain: if intel { t("Só aparece se ela estiver batendo no limite de potência.") } else { t("O mesmo clock com menos watts, ou mais clock com os mesmos. Quanto, só medindo: cada placa é diferente.") },
            risk: t(if intel { "Mais calor." } else { "Se passar do ponto, o jogo fecha ou a tela pisca. Voltagem menor não desgasta a peça." }),
            undo: t("Voltar o valor ao original no mesmo lugar."),
        });
    }
    let hot = s.cpu_temp.filter(|v| *v >= 84.0 && cpu >= 0.2 && enough);
    if let Some(heat) = hot {
        let proof = tr!("O processador ficou quase todo ocupado em {} do tempo, com média de {} °C, em {}.", percent(cpu), heat.round(), span);
        let what = match (r.system, r.laptop) {
            (System::Mac, _) => t("O macOS cuida delas. Deixe as saídas de ar livres e, num notebook, levante a parte de trás."),
            (_, true) => t("Use o programa do fabricante, ou a tecla de ventoinha do notebook, e levante a parte de trás dele."),
            (System::Linux, _) => t("Na BIOS, ou no programa CoolerControl."),
            _ => t("Na BIOS, ou no programa Fan Control."),
        };
        l.push(Tip { weight: 70, kind: "try", title: t("Ventoinhas mais fortes durante o jogo"), what, proof: proof.clone(), gain: t("Mais clock no mesmo jogo, porque o processador para de se segurar pelo calor."), risk: t("Só o barulho."), undo: t("Voltar para o automático.") });
        let chip = r.cpu.to_lowercase();
        let what = if chip.contains("intel") && r.system == System::Windows {
            Some(t("No ThrottleStop, em FIVR, olhe se aparece Locked. Em muitos notebooks a BIOS bloqueia, e aí não há caminho por programa. Se estiver livre, comece em −30 mV e desça de 10 em 10."))
        } else if chip.contains("intel") && r.system == System::Linux {
            Some(t("Com o programa intel-undervolt, comece em −30 mV e desça de 10 em 10. Em muitos notebooks a BIOS bloqueia, e aí não há caminho por programa."))
        } else if chip.contains("amd") {
            Some(t("Na BIOS, se ela tiver o Curve Optimizer, use um valor negativo para todos os núcleos, de 5 em 5."))
        } else {
            None
        };
        if let Some(what) = what.filter(|_| calm) {
            l.push(Tip { weight: 68, kind: "try", title: t("Ver se dá para baixar a voltagem do processador"), what, proof, gain: t("Mais clock no mesmo calor."), risk: t("Passando do ponto vem tela azul ou travamento. Salve tudo antes e teste por algumas horas."), undo: t("Tirar o valor e reiniciar.") });
        }
    }
    if let Some(short) = s.short.filter(|v| enough && *v >= 0.15) {
        l.push(Tip {
            weight: 66,
            kind: "try",
            title: t("Mais memória RAM, ou menos programas abertos"),
            what: t("Feche navegador e lançadores antes de jogar. Se continuar curto, mais memória resolve."),
            proof: tr!("Sobrou menos de 1,5 GB em {} do tempo, em {}.", percent(short), span),
            gain: t("Menos engasgos nos trechos em que ela acaba. A média de FPS quase não muda."),
            risk: t("Só o custo da peça."),
            undo: String::new(),
        });
    }
    l.sort_by_key(|x| std::cmp::Reverse(x.weight));
    l
}

/// What can be changed in this computer, and by whom.
fn reach(r: &Rig) -> Vec<(String, String)> {
    let mut l = Vec::new();
    let mut put = |name: &str, how: &str| l.push((t(name), t(how)));
    match (r.system, r.laptop) {
        (System::Mac, _) => put("Ventoinhas", "Quem cuida é o macOS."),
        (_, true) => put("Ventoinhas", "Pelo programa do fabricante do notebook."),
        (System::Linux, _) => put("Ventoinhas", "Pela BIOS ou pelo CoolerControl."),
        _ => put("Ventoinhas", "Pela BIOS ou pelo Fan Control."),
    }
    match (maker(&r.gpu), r.system) {
        ("nvidia", System::Windows) => put("Clock e voltagem da placa", "No Box Box com janela, em Desempenho, com teste que para no primeiro erro."),
        ("amd", System::Windows) => put("Clock e voltagem da placa", "AMD Software, em Desempenho, Ajuste."),
        ("intel", System::Windows) => put("Clock e voltagem da placa", "Programa de gráficos da Intel, em Desempenho."),
        ("nvidia" | "amd" | "intel", System::Linux) => put("Clock e voltagem da placa", "Pelo programa LACT, se o driver deixar."),
        (_, System::Mac) => put("Clock e voltagem da placa", "O macOS não deixa mudar."),
        _ => {}
    }
    match r.system {
        System::Mac => put("Voltagem do processador", "O macOS não deixa mudar."),
        _ if r.cpu.to_lowercase().contains("amd") => put("Voltagem do processador", "Curve Optimizer, na BIOS."),
        _ => put("Voltagem do processador", "Só se a BIOS não bloquear."),
    }
    match (r.system, r.laptop) {
        (System::Mac, _) => put("Peças que dá para trocar", "Quase nenhuma nos Macs novos: memória e disco vêm soldados."),
        (_, true) => put("Peças que dá para trocar", "Memória RAM e SSD, na maioria dos notebooks. Placa e processador costumam ser soldados."),
        _ => put("Peças que dá para trocar", "Todas. A que mais segura os seus jogos aparece nos conselhos, quando houver partidas medidas."),
    }
    l
}

/// Everything in words. `brief`: only the first three, for the person; the AI gets it all.
pub fn tell(r: &Rig, l: &[Ended], now: Moment, started: Option<Moment>, brief: bool) -> String {
    let (s, mut out) = (seen(l, now, started), String::new());
    let or = |v: &str| if v.is_empty() { t("não sei") } else { v.to_owned() };
    out += &tr!("Processador: {}. Placa: {}. Memória: {} GB.\n", or(&r.cpu), or(&r.gpu), (r.memory as f64 / 1_073_741_824.0).round());
    out += &if s.hours < ENOUGH {
        t("Preciso de pelo menos 1 hora de jogo medida para recomendar algo com base no seu uso. Eu meço quando os avisos estão ligados e um jogo está aberto: boxbox-linha avisa.")
    } else {
        let card = s.gpu.map_or_else(|| t("a placa não informa o uso"), |v| tr!("a placa ficou no limite em {} do tempo", percent(v)));
        let chip = s.cpu.map_or_else(|| t("o processador não informa o uso"), |v| tr!("o processador ficou quase todo ocupado em {}", percent(v)));
        tr!("Com base em {} de jogo dos últimos 45 dias, {} e {}.", hours((s.hours * 60.0).round() as u64), card, chip)
    };
    let tips = tips(r, &s);
    for x in tips.iter().take(if brief { 3 } else { usize::MAX }) {
        let waits = x.kind == "wait";
        let kind = t(if waits { "esperar" } else { "vale testar" });
        out += &format!("\n\n• {} ({kind}). {}", x.title, x.what);
        for (name, v) in [("Medido aqui", &x.proof), ("Ganho", &x.gain), ("Risco", &x.risk), ("Para desfazer", &x.undo)] {
            if !v.is_empty() {
                out += &format!("\n{}: {v}", t(name));
            }
        }
    }
    if tips.is_empty() && s.hours >= ENOUGH {
        out += &t("\nNada para mudar agora: nenhuma medida pede ajuste.");
    }
    if !brief || tips.is_empty() {
        out += &t("\n\nO que dá para mudar neste computador:");
        for (name, how) in reach(r) {
            out += &format!("\n• {name}: {how}");
        }
    }
    out + &t("\n\nEu só sugiro. Quem muda é você.")
}

#[cfg(test)]
mod tests {
    use super::*;

    fn at(d: i64, h: i64) -> Moment {
        Moment::new(2026, 12, d, h, 0).expect("a moment")
    }

    fn rig(gpu: &str, system: System) -> Rig {
        Rig { system, cpu: "Intel Core i7".to_owned(), gpu: gpu.to_owned(), laptop: true, memory: 16 << 30 }
    }

    fn one(d: i64, parts: [Option<f64>; 6], cut: bool) -> Ended {
        Ended { when: Some(at(d, 10)), last: Some(at(d, 12)), seconds: 7200.0, cut, parts }
    }

    #[test]
    fn only_what_was_measured_is_recommended() {
        let now = at(30, 9);
        let few = tell(&rig("NVIDIA GeForce RTX 4060", System::Linux), &[], now, None, true);
        assert!(few.contains("Preciso de pelo menos 1 hora") && !few.contains("Undervolt da placa") && few.contains("O que dá para mudar") && few.ends_with("Eu só sugiro. Quem muda é você."), "{few}");
        let l = [one(20, [Some(0.8), Some(0.3), Some(0.2), Some(90.0), Some(79.0), Some(90.0)], false)];
        let got = tell(&rig("NVIDIA GeForce RTX 4060", System::Linux), &l, now, None, false);
        assert!(got.contains("A placa ficou no limite em 80% do tempo, com média de 79 °C e 90 W, em 2 h em 1 partida.") && got.contains("LACT") && got.contains("intel-undervolt") && got.contains("Mais memória RAM") && got.contains("Risco: "), "{got}");
        let mac = tell(&rig("Apple M3", System::Mac), &l, now, None, false);
        assert!(!mac.contains("Undervolt da placa") && !mac.contains("ThrottleStop") && mac.contains("O macOS não deixa mudar."), "{mac}");
        // Old, or too short, does not count.
        assert!(tell(&rig("AMD Radeon", System::Linux), &[Ended { when: Some(at(1, 1).plus(-40 * 86_400)), ..l[0].clone() }], now, None, true).contains("Preciso de pelo menos"));
        let calm = tell(&rig("AMD Radeon", System::Linux), &[one(20, [Some(0.1), Some(0.1), Some(0.0), None, None, None], false)], now, None, true);
        assert!(calm.contains("Nada para mudar agora"), "{calm}");
    }

    /// A computer that falls is not told to move a voltage.
    #[test]
    fn with_falls_nothing_is_touched() {
        let l = [one(20, [Some(0.9), Some(0.5), None, Some(95.0), Some(85.0), None], false), one(25, [Some(0.9), None, None, None, None, None], true)];
        let fell = tell(&rig("AMD Radeon", System::Linux), &l, at(30, 9), Some(at(26, 8)), false);
        assert!(fell.contains("ainda não") && fell.contains("no meio de 1 partida") && !fell.contains("CoreCtrl") && !fell.contains("intel-undervolt"), "{fell}");
        // The program closed, and the computer went on: it is not a fall.
        assert!(!tell(&rig("AMD Radeon", System::Linux), &l, at(30, 9), Some(at(24, 8)), false).contains("ainda não"));
    }
}
