//! What is made here, opened by programs that are not ours: LibreOffice turns each one into pages, and poppler reads them. Only in
//! rust.yml: `cargo test -p boxbox-linha --test documentos_de_verdade -- --ignored`.
use boxbox_linha::made;
use std::path::Path;
use std::process::Command;

fn ran(program: &str, how: &[&str], at: &Path) -> String {
    let out = Command::new(program).args(how).current_dir(at).output().expect("it opens");
    assert!(out.status.success(), "{program}: {}", String::from_utf8_lossy(&out.stderr));
    String::from_utf8_lossy(&out.stdout).into_owned()
}

const SLIDES: &str = "cor: #0F766E\n# Horta da vila\nO que plantar em cada mês do ano\nnota: Boa tarde a todos.\n## Quanto muda\n> 42% | menos água na rega\n> R$ 80 | de gasto por mês\n> 3 | canteiros novos\n## Quem faz o quê\n- Ana: rega de manhã e anota a chuva\n- Leo: colhe aos sábados\n- Todos: limpeza no fim do mês\n## Colheita deste ano\nEm quilos, de janeiro a junho\nbarra: Tomate; 12 kg\nbarra: Alface; 7,5 kg\nbarra: Couve; 9 kg\n## Preços\n| O quê | Quanto | Onde |\n|---|---|---|\n| Adubo | R$ 30 | Loja da praça |\n| Mudas | R$ 12,50 | Feira |\n# O que vem depois\n## Uma ideia\nPlantar é cuidar um pouco todo dia, e não muito de vez em quando.\n## Próximos passos\n- Comprar as mudas até sexta\n- Marcar o mutirão & avisar os vizinhos\n- Medir a água por 30 dias";
const TEXT: &str = "# Ata da reunião (março)\nEstiveram presentes **Ana** e **Leo**, e ficou combinado o que segue.\n\n## Decisões\n- Comprar 3 caixas → até sexta\n- **Leo** avisa os vizinhos; custo de R$ 120,50\n\n## Texto\nUm parágrafo comprido, que precisa passar de uma linha para outra sem perder nenhuma palavra no caminho, porque é assim que as pessoas escrevem quando têm muito o que contar.\n";

#[test]
#[ignore = "opens other programs"]
fn other_programs_open_what_is_made_here() {
    let at = std::env::temp_dir().join(format!("boxbox-documentos-{}", std::process::id()));
    std::fs::create_dir_all(&at).expect("a folder");
    let long = format!("{TEXT}{}", "Mais uma linha da ata, igual a todas as outras.\n".repeat(60));
    let table = "Dia;O quê;Valor\n01/12/2026;Luz;R$ 120,50\n02/12/2026;Água;R$ 60,00";
    for (kind, text, pages, words) in [
        ("pptx", SLIDES, 8, &["Horta da vila", "42%", "rega de manhã", "Tomate", "7,5 kg", "Loja da praça", "Plantar é cuidar", "mutirão & avisar"][..]),
        ("pdf", &long, 2, &["Ata da reunião (março)", "Ana e Leo", "->", "R$ 120,50", "2/2"]),
        ("docx", TEXT, 1, &["Ata da reunião (março)", "Ana e Leo", "→", "R$ 120,50"]),
        ("xlsx", table, 1, &["Luz", "R$ 120,50", "Água"]),
    ] {
        std::fs::write(at.join(format!("{kind}.{kind}")), made::bytes(kind, text).expect("made")).expect("written");
        if kind != "pdf" {
            ran("soffice", &["--headless", "--convert-to", "pdf", &format!("{kind}.{kind}")], &at);
        }
        let file = format!("{kind}.pdf");
        let said = ran("pdftotext", &["-layout", &file, "-"], &at).split_whitespace().collect::<Vec<_>>().join(" ");
        assert!(words.iter().all(|w| said.contains(w)), "{kind}: {said}");
        let count = ran("pdfinfo", &[&file], &at).lines().find_map(|l| l.strip_prefix("Pages:").map(|n| n.trim().to_owned()));
        assert_eq!(count.as_deref(), Some(pages.to_string().as_str()), "{kind}: {said}");
        println!("{kind}: {pages} páginas. {said}");
        ran("pdftoppm", &["-r", "40", "-png", &file, kind], &at);
    }
    // The pages, to be looked at by a person: whoever reads the log puts them back together.
    if std::env::var_os("GITHUB_ACTIONS").is_some() {
        println!("{}", ran("bash", &["-c", "tar czf - *.png | base64 -w0 | sed 's/^/PAGINAS /'"], &at));
    }
    let _ = std::fs::remove_dir_all(&at);
}
