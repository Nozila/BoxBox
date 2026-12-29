//! The agent on a screen that does not exist: the steps an AI would write, the rules, and how it knows that it is over.
use boxbox_agente::checks;
use boxbox_agente::fake::Fake;
use boxbox_agente::hands::{act, Click, Did, Look, Lost, Place, Rules, Screen};
use boxbox_agente::steps::Line;
use boxbox_guarda::guard::{Area, Sight, Spot, Step};

fn spot(kind: &str, name: &str) -> Spot {
    Spot { kind: kind.to_owned(), name: name.to_owned(), ..Spot::default() }
}

fn window(title: &str, spots: &[(&str, &str)]) -> Sight {
    let spots = spots.iter().map(|(kind, name)| spot(kind, name)).collect();
    Sight { app: "app.exe".to_owned(), title: title.to_owned(), spots, ..Sight::default() }
}

fn line(s: &str) -> Line {
    Line::parse(s).expect("a step")
}

fn see(screen: &mut Fake) -> Look {
    screen.look().expect("a look")
}

/// Looks and carries out one step, with the yes of the person or without it.
fn step(screen: &mut Fake, request: &str, what: &str, yes: bool) -> Result<Did, Lost> {
    let seen = see(screen);
    act(screen, &seen, &line(what), &Rules::of(request), yes)
}

fn club() -> Fake {
    let windows = vec![
        window("Clube", &[("texto", "Sair do clube"), ("menu", "Sair do clube"), ("menu", "Convidar")]),
        window("Sair do clube?", &[("botão", "Sair do clube"), ("botão", "Cancelar")]),
        window("Amigos", &[("item", "Leo"), ("item", "Bia")]),
    ];
    Fake::new(windows).on(0, "clicar Sair do clube", 1).on(1, "clicar Sair do clube", 2).on(1, "clicar Cancelar", 0)
}

/// The whole way: each step looks, does and checks, and it is over only when the question was answered and is gone.
#[test]
fn a_request_from_beginning_to_end() {
    let (mut screen, request) = (club(), "sai desse clube");
    let mut over = Vec::new();
    for what in ["clicar \"Sair do clube\"", "clicar 1 \"Sair do clube\""] {
        let before = see(&mut screen);
        assert_eq!(act(&mut screen, &before, &line(what), &Rules::of(request), true), Ok(Did::Done), "{what}");
        let last = Step { verb: "clicar".to_owned(), target: "Sair do clube".to_owned(), ..Step::default() };
        let now = see(&mut screen);
        over.push(checks::confirmed(request, Some(&last), Some(&before.sight), Some(&now.sight)));
    }
    assert_eq!(over, [false, true]);
    assert_eq!(screen.done, ["clicar Sair do clube", "clicar Sair do clube"]);
}

#[test]
fn opening_the_choices_is_not_choosing() {
    let windows = vec![
        window("Quarto", &[("item", "Cortina, fechada")]),
        window("Cortina", &[("opção", "Aberta"), ("opção", "Meio aberta")]),
    ];
    let mut screen = Fake::new(windows).on(0, "clicar Cortina, fechada", 1);
    let (request, before) = ("deixa a cortina aberta", see(&mut screen));
    assert_eq!(step(&mut screen, request, "clicar 1", false), Ok(Did::Done));
    let last = Step { verb: "clicar".to_owned(), target: "Cortina, fechada".to_owned(), ..Step::default() };
    let now = see(&mut screen);
    assert!(checks::choosing(request, Some(&last), Some(&before.sight), Some(&now.sight)).is_some());
}

#[test]
fn what_is_risky_waits_for_a_yes_and_money_never_goes() {
    let buttons = [("botão", "Excluir conversa"), ("botão", "Finalizar compra")];
    let mut screen = Fake::new(vec![window("Loja", &buttons)]);
    assert!(matches!(step(&mut screen, "faz isso", "clicar 1", false), Ok(Did::Ask(_))));
    assert!(matches!(step(&mut screen, "faz isso", "clicar 2", true), Ok(Did::No(_))));
    assert!(screen.done.is_empty());
    assert_eq!(step(&mut screen, "faz isso", "clicar 1", true), Ok(Did::Done));
    assert_eq!(screen.done, ["clicar Excluir conversa"]);
}

/// While the person was deciding, another window came. What is in the same place there is not what the yes was for.
#[test]
fn a_yes_is_only_for_the_screen_it_was_said_about() {
    let windows = vec![window("Conversa", &[("botão", "Excluir conversa")]), window("Disco", &[("botão", "Excluir tudo")])];
    let mut screen = Fake::new(windows);
    let seen = see(&mut screen);
    let what = line("clicar 1");
    assert!(matches!(act(&mut screen, &seen, &what, &Rules::of("apaga a conversa"), false), Ok(Did::Ask(_))));
    screen.show(1);
    assert_eq!(act(&mut screen, &seen, &what, &Rules::of("apaga a conversa"), true), Err(Lost::Changed));
    assert!(screen.done.is_empty());
}

#[test]
fn no_key_stays_down() {
    let mut screen = Fake::new(vec![window("Texto", &[]), window("Salvo", &[])]).on(0, "tecla ctrl+s", 1);
    assert_eq!(step(&mut screen, "salva", "tecla ctrl+s", false), Ok(Did::Done));
    assert!(screen.held().is_empty() && see(&mut screen).sight.title == "Salvo");
    screen.breaks_in = Some(1);
    assert!(matches!(step(&mut screen, "salva", "tecla ctrl+s", false), Err(Lost::Broken(_))));
    assert!(screen.held().is_empty());
}

/// Several shortcuts in a row, one key held for some time, and a name that no key has.
#[test]
fn keys_in_a_row_and_held() {
    let mut screen = Fake::new(vec![window("Texto", &[("texto", "Oi")])]);
    assert_eq!(step(&mut screen, "copia tudo", "tecla Ctrl + A ctrl+c", false), Ok(Did::Done));
    assert_eq!(step(&mut screen, "anda", "tecla w 1s", false), Ok(Did::Done));
    assert_eq!(screen.done, ["tecla ctrl+a", "tecla ctrl+c", "tecla w"]);
    for bad in ["tecla fn+a", "tecla a b 2s"] {
        assert!(matches!(step(&mut screen, "faz isso", bad, false), Err(Lost::Broken(_))), "{bad}");
    }
    assert!(screen.held().is_empty() && screen.done.len() == 3);
}

/// Enter presses the button that has the focus, and sends what is in the box of a message.
#[test]
fn enter_answers_for_what_has_the_focus() {
    let ask = |kind: &str, name: &str, yes: bool| {
        let mut w = window("Loja", &[(kind, name)]);
        w.focus = Some(spot(kind, name));
        let mut screen = Fake::new(vec![w]);
        let did = step(&mut screen, "faz isso", "tecla enter", yes).expect("an answer");
        (did, screen.done)
    };
    for (kind, name) in [("botão", "Excluir conversa"), ("campo", "Mensagem")] {
        let (did, done) = ask(kind, name, false);
        assert!(matches!(did, Did::Ask(_)) && done.is_empty(), "{name}: {did:?}");
        assert_eq!(ask(kind, name, true), (Did::Done, vec!["tecla enter".to_owned()]), "{name}");
    }
    assert!(matches!(ask("botão", "Finalizar compra", true).0, Did::No(_)));
    assert_eq!(ask("campo", "Nome", false).0, Did::Done);
    assert_eq!(ask("botão", "Salvar", false).0, Did::Done);
}

#[test]
fn the_right_button_over_a_button_is_a_click() {
    let mut screen = Fake::new(vec![window("Loja", &[("botão", "Excluir conversa"), ("item", "Excluir depois")])]);
    assert!(matches!(step(&mut screen, "faz isso", "direito 1", false), Ok(Did::Ask(_))));
    assert_eq!(step(&mut screen, "faz isso", "direito 2", false), Ok(Did::Done));
    assert_eq!(screen.done, ["direito Excluir depois"]);
}

/// The files of cases do not write how a switch is, so these are here. The same ones are in src/TestsAgent.cs.
#[test]
fn a_switch_went_the_way_that_was_asked() {
    let air = |plane: &str, blue: &str| {
        let mut w = window("Config", &[("caixa", "Modo avião"), ("caixa", "Bluetooth")]);
        (w.spots[0].mark, w.spots[1].mark) = (Some(plane.to_owned()), Some(blue.to_owned()));
        w
    };
    let on = |before: Sight, now: Sight| checks::switched(Some(&before), Some(&now), "liga o modo avião");
    assert_eq!(on(air("desligado", "ligado"), air("ligado", "ligado")).as_deref(), Some("Modo avião"));
    assert_eq!(on(air("ligado", "ligado"), air("desligado", "ligado")), None);
    assert_eq!(on(air("ligado", "desligado"), air("ligado", "ligado")), None);
    assert_eq!(on(air("ligado", "ligado"), air("ligado", "ligado")), None);
    let told = |s: &str| window("Config", &[("botão", s)]);
    assert_eq!(on(told("Modo avião: desligado"), told("Modo avião: ligado")).as_deref(), Some("Modo avião"));
}

/// A screen that falls over in the middle of a shortcut.
struct Falls(Vec<String>);

impl Screen for Falls {
    fn look(&mut self) -> Result<Look, Lost> {
        Ok(Look::default())
    }
    fn click(&mut self, _: Place, _: Click) -> Result<(), Lost> {
        Ok(())
    }
    fn write(&mut self, _: Place, _: &str) -> Result<(), Lost> {
        Ok(())
    }
    fn hold(&mut self, _: u64, key: &str) -> Result<(), Lost> {
        assert!(key != "s", "it falls here");
        self.0.push(key.to_owned());
        Ok(())
    }
    fn release(&mut self) {
        self.0.clear();
    }
}

#[test]
fn no_key_stays_down_after_a_panic() {
    let mut screen = Falls(Vec::new());
    let fell = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        act(&mut screen, &Look::default(), &line("tecla ctrl+shift+s"), &Rules::of("salva"), false)
    }));
    assert!(fell.is_err() && screen.0.is_empty());
}

#[test]
fn writes_only_in_fields_and_never_a_password() {
    let mut form = window("Cadastro", &[("texto", "Nome"), ("campo", "Nome"), ("campo", "Senha"), ("botão", "Enviar")]);
    form.spots[2].secret = true;
    form.spots[2].value = "não é para ler".to_owned();
    form.spots[3].off = true;
    let mut screen = Fake::new(vec![form]);
    assert_eq!(step(&mut screen, "preenche", "escrever \"Nome\" | Ana", false), Ok(Did::Done));
    assert!(matches!(step(&mut screen, "preenche", "escrever 3 | abc", true), Ok(Did::No(_))));
    let seen = see(&mut screen).sight;
    assert_eq!((seen.spots[1].value.as_str(), seen.spots[2].value.as_str()), ("Ana", ""));
    assert_eq!(step(&mut screen, "preenche", "clicar 4", true), Ok(Did::Missing));
    assert_eq!(step(&mut screen, "preenche", "clicar 1 \"Enviar\"", true), Ok(Did::Missing));
    assert_eq!(step(&mut screen, "preenche", "clicar 9", true), Ok(Did::Missing));
    assert_eq!(screen.done, ["escrever Nome"]);
}

/// A warning beside the window: its button has the next number, the name is found there, and the rules look at it.
#[test]
fn the_windows_beside_can_be_used() {
    let side = Sight { kin: true, window: 2, ..window("Aviso", &[("botão", "Agora não"), ("botão", "Excluir tudo")]) };
    let main = Sight { sides: vec![side], ..window("Notas", &[("botão", "Nova nota"), ("campo", "Título")]) };
    let mut screen = Fake::new(vec![main]);
    assert_eq!(step(&mut screen, "faz isso", "clicar 3", false), Ok(Did::Done));
    assert_eq!(step(&mut screen, "faz isso", "clicar \"agora nao\"", false), Ok(Did::Done));
    assert!(matches!(step(&mut screen, "faz isso", "clicar \"Excluir tudo\"", false), Ok(Did::Ask(_))));
    assert_eq!(step(&mut screen, "faz isso", "clicar 5", false), Ok(Did::Missing));
    assert_eq!(screen.done, ["clicar Agora não", "clicar Agora não"]);
}

/// A point of the picture has the same rules as a name: what is there is looked at first, and then what the AI says that it is.
#[test]
fn a_point_is_what_is_there() {
    let at = |x: i32, w: i32| Area { x, y: 100, w, h: 40 };
    let thing = |kind: &str, name: &str, place: Area| Spot { place, ..spot(kind, name) };
    let spots = vec![
        thing("botão", "Excluir conversa", at(100, 200)),
        thing("texto", "Excluir", at(150, 50)),
        thing("botão", "Finalizar compra", at(400, 200)),
        thing("botão", "Detalhes", at(700, 200)),
    ];
    // Each thousandth of its width is two points of the screen.
    let frame = Area { x: 0, y: 0, w: 2000, h: 1000 };
    let whole = Sight { spots, place: frame, ..window("Loja", &[]) };
    let go = |w: &Sight, what: &str, yes: bool| {
        let mut screen = Fake::new(vec![w.clone()]);
        let mut seen = see(&mut screen);
        seen.sight.frame = (w.place.w > 0).then_some(frame);
        (act(&mut screen, &seen, &line(what), &Rules::of("faz isso"), yes), screen.done.concat())
    };
    let done = |what: &str| (Ok(Did::Done), what.to_owned());
    assert_eq!(go(&whole, "ponto 375 120 | a engrenagem", false), done("ponto 750 120"));
    assert_eq!(go(&whole, "ponto duplo 900 900 | a foto", false), done("ponto duplo 1800 900"));
    assert_eq!(go(&whole, "ponto direito 1000 1000 | o canto", false), done("ponto direito 1999 999"));
    // The text over the button does not hide it, and the name that the AI gives does not either.
    for what in ["ponto 80 120 | a foto", "ponto 55 120 | a foto", "ponto 900 900 | excluir tudo", "ponto 900 900"] {
        let (did, acts) = go(&whole, what, false);
        assert!(matches!(did, Ok(Did::Ask(_))) && acts.is_empty(), "{what}: {did:?}");
    }
    assert_eq!(go(&whole, "ponto 80 120 | a foto", true), done("ponto 160 120"));
    assert!(matches!(go(&whole, "ponto 220 120 | a foto", true).0, Ok(Did::No(_))));
    // Something does not say where it is, and it may be there.
    let mut lost = whole.clone();
    lost.spots[0].place = Area::default();
    assert!(matches!(go(&lost, "ponto 900 900 | a foto", false).0, Ok(Did::Ask(_))));
    // A stroke answers for both of its ends, also when what is there are only the words of the button.
    assert_eq!(go(&whole, "tracar 300 500 600 900 | a área", false), done("tracar 600 500 1200 900"));
    assert_eq!(go(&whole, "tracar 300 500, 400 600, 1000 1000", false), done("tracar 600 500 1999 999"));
    for what in ["tracar 80 120 300 500", "tracar 300 500 80 120", "tracar 55 120 56 121 | a foto"] {
        let (did, acts) = go(&whole, what, false);
        assert!(matches!(did, Ok(Did::Ask(_))) && acts.is_empty(), "{what}: {did:?}");
    }
    assert_eq!(go(&whole, "tracar 80 120 300 500", true), done("tracar 160 120 600 500"));
    assert!(matches!(go(&whole, "tracar 300 500 220 120", true).0, Ok(Did::No(_))));
    assert!(matches!(go(&lost, "tracar 300 500 600 900", false).0, Ok(Did::Ask(_))));
    let files = Sight { app: "explorer.exe".to_owned(), ..whole.clone() };
    assert!(matches!(go(&files, "tracar 300 500 600 900", false).0, Ok(Did::Ask(_))));
    // It is not known what the picture covers, or the point is outside of it.
    assert_eq!(go(&Sight { place: Area::default(), ..whole.clone() }, "tracar 1 2 3 4", true).0, Ok(Did::Unknown));
    assert_eq!(go(&Sight { place: Area::default(), ..whole.clone() }, "ponto 10 10 | a foto", true).0, Ok(Did::Unknown));
    assert_eq!(go(&whole, "ponto 1001 10 | a foto", true).0, Ok(Did::Unknown));
}

/// The name in another language, only the beginning of it, or the kind of thing that the text is for.
#[test]
fn near_names_are_found() {
    let spots = [("botão", "Settings"), ("item", "Conversa com a Bruna, 2 novas"), ("texto", "Nome"), ("campo", "Nome completo")];
    let mut screen = Fake::new(vec![window("Clube", &spots)]);
    for (what, done) in [
        ("clicar \"Configurações\"", "clicar Settings"),
        ("clicar \"conversa com a bruna\"", "clicar Conversa com a Bruna, 2 novas"),
        ("escrever \"Nome\" | Ana", "escrever Nome completo"),
        ("escrever - | Ana", "escrever Nome completo"),
    ] {
        assert_eq!(step(&mut screen, "faz isso", what, false), Ok(Did::Done), "{what}");
        assert_eq!(screen.done.last().map(String::as_str), Some(done), "{what}");
    }
    assert_eq!(step(&mut screen, "faz isso", "clicar \"Impressora\"", false), Ok(Did::Missing));
}

/// What a screen cannot do is said, and the rules still come first.
#[test]
fn what_a_screen_cannot_do_is_said() {
    let mut screen = Fake::new(vec![window("Notas", &[("botão", "Nova nota")])]);
    assert_eq!(step(&mut screen, "abre a agenda", "abrir agenda", false), Err(Lost::Unable));
    assert_eq!(step(&mut screen, "desce", "rolar baixo 3", false), Err(Lost::Unable));
    assert!(matches!(step(&mut screen, "abre", "abrir https://nubank.com.br", true), Ok(Did::No(_))));
    assert_eq!(step(&mut screen, "risca", "tracar 1 2 3 4", false), Ok(Did::Unknown));
}

/// The destination is asked about, a number alone or a name are enough, and a thing is never dropped on itself.
#[test]
fn drags_one_thing_to_another() {
    let layers = window("Desenho", &[("item", "Camada 1"), ("item", "Camada 2"), ("item", "Lixeira"), ("botão", "Pagar")]);
    let mut screen = Fake::new(vec![layers, window("Desenho", &[("item", "Camada 2")])]).on(0, "arrastar Camada 1 | Lixeira", 1);
    let mut go = |what: &str, yes| step(&mut screen, "arruma as camadas", what, yes);
    assert_eq!(go("arrastar 1 \"Camada 1\" | 2 \"Camada 2\"", false), Ok(Did::Done));
    assert_eq!(go("arrastar \"Camada 2\" | 1", false), Ok(Did::Done));
    assert_eq!(go("arrastar 1 | 1", true), Ok(Did::Missing));
    assert_eq!(go("arrastar 1 | \"Camada 9\"", true), Ok(Did::Missing));
    assert!(matches!(go("arrastar 1 | \"Pagar\"", true), Ok(Did::No(_))));
    assert!(matches!(go("arrastar 1 | 3", false), Ok(Did::Ask(why)) if why.contains("Lixeira")));
    assert_eq!(go("arrastar 1 | 3", true), Ok(Did::Done));
    assert_eq!(screen.done, ["arrastar Camada 1 | Camada 2", "arrastar Camada 2 | Camada 1", "arrastar Camada 1 | Lixeira"]);
    assert_eq!(line("arrastar 1 \"Camada 1\" | 2 \"Camada 2\"").doing("Camada 1"), "Arrastando Camada 1 para Camada 2");
}
