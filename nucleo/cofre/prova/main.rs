//! Talks with who keeps the chest, in the machine of the tests. It has no use for anybody else, and is never delivered.
#[cfg(not(windows))]
fn main() {}

#[cfg(windows)]
fn main() -> std::process::ExitCode {
    use boxbox_cofre::fields::Fields;
    use boxbox_cofre::serve::{read, tag, write, PIPE};
    use boxbox_sistema::hall::{enter, SYSTEM};

    let refused = std::env::args().nth(1).as_deref() == Some("recusado");
    let mut bad = 0;
    let mut say = |what: &str, ok: bool| {
        println!("{}{what}", if ok { "ok    " } else { "FALHA " });
        bad += u8::from(!ok);
    };
    let mut pipe = match enter(PIPE, SYSTEM) {
        Ok(p) => p,
        Err(e) => {
            println!("FALHA não entrou: {e}");
            return std::process::ExitCode::FAILURE;
        }
    };
    let mut ask = |word: &str, who: &str, more: &[(u8, &[u8])]| -> Option<Fields> {
        let mut f = Fields::new().with(tag::WORD, word).with(tag::WHO, who);
        more.iter().for_each(|(t, v)| f.put(*t, v));
        write(&mut pipe, &f).ok()?;
        read(&mut pipe).ok().flatten()
    };
    let word = |f: &Option<Fields>| f.as_ref().map_or_else(|| "nada".to_owned(), |f| f.text(tag::WORD));
    if refused {
        let r = ask("estado", "pessoa", &[]);
        say("programa fora da pasta protegida não recebe resposta", r.is_none());
    } else {
        let r = ask("criar", "pessoa", &[]);
        say(&format!("cofre criado ({})", word(&r)), word(&r) == "ok");
        // It is not a real password: the machine looks for it later in the files and in the memory.
        let pass: String = ["SENHA", "plantada", "7Kq", "na", "maquina"].join("-");
        let r = ask("juntar", "pessoa", &[(tag::NAME, b"Horta da Ana"), (tag::SITE, b"example.com"), (tag::PASSWORD, pass.as_bytes())]);
        let alias = r.as_ref().map(|f| f.text(tag::ALIAS)).unwrap_or_default();
        say("conta guardada", word(&r) == "ok" && alias.starts_with("conta-"));
        let r = ask("listar", "ia", &[]);
        say("a IA vê o apelido e não a senha", word(&r) == "ok" && r.is_some_and(|f| f.all(tag::VIEW).count() == 1 && !f.pack().bytes().windows(pass.len()).any(|w| w == pass.as_bytes())));
        let r = ask("mostrar", "pessoa", &[(tag::ALIAS, alias.as_bytes()), (tag::PART, &[1])]);
        say(&format!("sem o sim da pessoa a senha não sai ({})", word(&r)), word(&r) == "sem-confirmar");
        let r = ask("mostrar", "ia", &[(tag::ALIAS, alias.as_bytes()), (tag::PART, &[1])]);
        say(&format!("para a IA nunca sai ({})", word(&r)), word(&r) == "so-a-pessoa");
    }
    std::process::ExitCode::from(bad)
}
