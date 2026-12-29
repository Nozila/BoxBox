//! The agent on a screen that does not exist: the steps an AI would write, the rules, and how it knows that it is over.
use boxbox_agente::checks;
use boxbox_agente::fake::Fake;
use boxbox_agente::hands::{act, Click, Did, Look, Lost, Place, Screen};
use boxbox_agente::steps::Line;
use boxbox_guarda::guard::{Sight, Spot, Step};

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
    act(screen, &seen, &line(what), request, yes)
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
        assert_eq!(act(&mut screen, &before, &line(what), request, true), Ok(Did::Done), "{what}");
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
    assert!(matches!(act(&mut screen, &seen, &what, "apaga a conversa", false), Ok(Did::Ask(_))));
    screen.show(1);
    assert_eq!(act(&mut screen, &seen, &what, "apaga a conversa", true), Err(Lost::Changed));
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
        act(&mut screen, &Look::default(), &line("tecla ctrl+shift+s"), "salva", false)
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
