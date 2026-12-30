//! What an AI may ask for while it talks: the table of src/Kit.cs, with what works on the three systems, and how a call is read. The
//! calls are lines of text, because every AI writes text and not every one has a way of its own for this.
use crate::craft;
use crate::json::Json;
use crate::rx::{group, rx};
use crate::term;
use boxbox_guarda::text::plain;

/// A field of a tool, whether it cannot be missing, and what goes in it.
type Field = (&'static str, bool, &'static str);

pub const TABLE: &[(&str, &str, &[Field])] = &[
    (craft::TOOL, craft::ABOUT, &[("area", false, craft::AREA), ("criterios", true, craft::POINTS)]),
    ("buscar_na_web", "Busca no Google fatos atuais: notícias, preços, placares, lugares, horários.", &[("pergunta", true, "o que buscar")]),
    ("ler_pagina", "Lê o texto de uma página da internet.", &[("endereco", true, "começando com https://")]),
    ("jogos_gratis", "Jogos pagos que estão de graça para resgatar agora na Epic, Steam e outras lojas.", &[]),
    ("clima", "Tempo agora e previsão de uma cidade.", &[("cidade", false, "vazio usa a da pessoa"), ("dias", false, "de 1 a 5")]),
    ("cotacao", "Cotação em reais, ao vivo.", &[("moeda", true, "USD, EUR, GBP, ARS, JPY, CAD, CHF ou BTC"), ("valor", false, "quanto converter"), ("de_reais", false, "true para converter reais na moeda")]),
    ("calcular", "Conta exata ou conversão de medida. Use sempre que houver número.", &[("conta", true, "como 1500*(1+0.01)^12, 18% de 340, sqrt(2) ou 5 milhas em km")]),
    ("datas", "Soma dias a uma data ou conta os dias entre duas.", &[("inicio", false, "AAAA-MM-DD, vazio é hoje"), ("fim", false, "AAAA-MM-DD"), ("somar_dias", false, "pode ser negativo")]),
    ("lembrete", "Marca um lembrete.", &[("texto", true, "do que lembrar"), ("quando", false, "AAAA-MM-DDTHH:MM"), ("minutos", false, "daqui a quantos minutos")]),
    ("timer", "Começa um timer.", &[("segundos", true, "duração"), ("nome", false, "nome curto")]),
    ("alarme", "Marca um alarme.", &[("hora", true, "0 a 23"), ("minuto", false, "0 a 59"), ("amanha", false, "true se for amanhã"), ("nome", false, "nome curto")]),
    ("anotar", "Guarda uma nota.", &[("texto", true, "a nota")]),
    ("procurar_guardado", "Procura em notas, memórias e conversas antigas.", &[("termo", true, "palavras do que procurar"), ("dias", false, "quantos dias para trás, padrão 90")]),
    ("agendar_tarefa", "Agenda algo para o Box Box fazer sozinho, repetido ou uma vez só, ou vigia uma cotação ou página.", &[("frase", true, "uma frase completa, como: todo dia às 8h me diz o tempo, ou: amanhã às 8h abre o YouTube, ou: toda segunda às 9h me lembra de pagar o aluguel, ou: me avisa quando o dólar passar de 6, ou: me avisa quando a página exemplo.com mudar")]),
    ("criar_meta", "Cria uma meta: um trabalho longo que o Box Box faz em segundo plano, conferindo cada ponto antes de dizer que acabou. Use quando o pedido precisar de muitas etapas ou a pessoa disser que só pode parar quando estiver pronto.", &[("meta", true, "o que precisa existir no fim, completo")]),
    ("dividir_em_partes", "Faz de 2 a 4 partes de um pedido grande, cada uma por si, e devolve o resultado de cada uma. Use só quando uma parte não depende da outra, como pesquisar três produtos.", &[("partes", true, "uma por linha, cada uma completa e compreensível sozinha")]),
    ("tarefas_agendadas", "Lista as tarefas agendadas, com a próxima vez e o último resultado.", &[]),
    ("arquivos", "Procura arquivos pelo nome, mostra o que ocupa espaço ou organiza uma pasta na hora. Nada é apagado e dá para desfazer.", &[("acao", true, "procurar, espaco ou organizar"), ("nome", false, "palavras do nome do arquivo"), ("pasta", false, "downloads, área de trabalho, documentos, imagens, vídeos ou músicas"), ("por", false, "tipo ou mes")]),
    ("mexer_em_arquivos", "Move, copia, muda o nome ou manda para a Lixeira arquivos que a pessoa citou. Mover, copiar e renomear acontece na hora e dá para desfazer; para a Lixeira ela vê a lista e decide.", &[("acao", true, "mover, copiar, renomear ou lixeira"), ("nomes", true, "nome ou caminho de cada arquivo, separados por |"), ("para", false, "a pasta de destino, como Documentos/Notas, ou o nome novo")]),
    ("ler_arquivo", "Lê o que está escrito em um arquivo da pessoa: texto, Word, Excel, PowerPoint ou PDF.", &[("nome", true, "nome ou caminho, como aparece em arquivos")]),
    ("editar_planilha", "Escreve em uma planilha .xlsx ou .csv que a pessoa já tem: linhas novas no fim ou o valor de células. Não apaga contas e dá para desfazer. Leia com ler_arquivo antes, para acertar as colunas.", &[("nome", true, "nome ou caminho do arquivo"), ("acao", true, "acrescentar ou trocar"), ("conteudo", true, "para acrescentar, uma linha por linha da tabela, colunas separadas por ponto e vírgula, na ordem das que já existem. Para trocar, uma célula por linha, como B3; 120,50"), ("aba", false, "nome da aba, vazio para a primeira")]),
    ("criar_documento", "Cria um arquivo novo em Documentos. Nunca muda um que já existe. Escreva o conteúdo completo, pronto para usar.", &[("tipo", true, "docx, xlsx, pptx, pdf, csv ou txt"), ("nome", true, "nome curto do arquivo"), ("conteudo", true, "o texto inteiro. Em docx e pdf: # título, ## subtítulo, - item e **negrito**. Em xlsx e csv: uma linha por linha da tabela, colunas separadas por ponto e vírgula, a primeira com os nomes. Em pptx, uma ideia por slide, de 5 a 12 slides: # capa (com uma linha embaixo), ## título do slide, - item, - Nome: explicação (vira duas colunas), > 42% | o que é (número grande, até 4), tabela com | entre colunas, barra: nome; valor (gráfico, uma linha por barra), nota: o que se fala nesse slide. Antes da capa pode ter cor: #1D4ED8 e tema: escuro. Só números que você sabe de verdade")]),
    ("guardar_memoria", "Guarda algo duradouro sobre a pessoa.", &[("texto", true, "frase curta e completa, em terceira pessoa")]),
    ("atualizar_memoria", "Troca uma memória que mudou.", &[("antiga", true, "parte do texto antigo"), ("nova", true, "o texto novo inteiro")]),
    ("esquecer_memoria", "Apaga uma memória.", &[("texto", true, "o que esquecer")]),
    ("ler_emails", "Os e-mails recebidos da pessoa, só leitura.", &[("de_ou_assunto", false, "nome de quem mandou ou palavra do assunto, vazio para todos"), ("so_nao_lidos", false, "true para só os novos")]),
    ("escrever_email", "Prepara um e-mail da conta da pessoa. Não envia: ela vê tudo e decide.", &[("para", true, "o endereço, ou o nome de quem já escreveu para ela"), ("assunto", false, "vazio para eu tirar do texto"), ("texto", true, "o e-mail inteiro, pronto, na primeira pessoa"), ("responde", false, "true quando é resposta ao último e-mail dessa pessoa")]),
    ("ver_agenda", "Compromissos de um dia ou de vários.", &[("a_partir_de", false, "0 hoje, 1 amanhã, -1 ontem"), ("dias", false, "de 1 a 31")]),
    ("procurar_na_agenda", "Procura um compromisso pelo nome.", &[("termo", true, "palavra do compromisso")]),
    ("criar_compromisso", "Marca um compromisso, com lembrete.", &[("titulo", true, "o quê"), ("inicio", true, "AAAA-MM-DDTHH:MM"), ("minutos", false, "duração"), ("local", false, "onde")]),
    ("lista_de_compras", "Lê ou muda a lista de compras.", &[("acao", true, "ler, adicionar, remover ou limpar"), ("itens", false, "separados por vírgula")]),
    ("gastos", "Consulta, registra ou desfaz gastos.", &[("acao", true, "consultar, gasto, entrada, listar ou desfazer"), ("valor", false, "em reais"), ("descricao", false, "onde ou com o quê"), ("periodo", false, "hoje, ontem, semana, mes ou mes_passado")]),
    ("combinados", "O que a pessoa prometeu e o que prometeram a ela.", &[("acao", true, "listar, criar ou concluir"), ("o_que", false, "a ação no infinitivo"), ("quem", false, "a outra pessoa"), ("meu", false, "true se foi a pessoa que prometeu"), ("prazo", false, "AAAA-MM-DD ou AAAA-MM-DDTHH:MM")]),
    ("receitas", "Receitas guardadas.", &[("acao", true, "listar, ver, comecar ou parar"), ("nome", false, "qual")]),
    ("importar_receita", "Guarda uma receita de uma página ou de um texto.", &[("origem", true, "o endereço ou o texto inteiro"), ("comecar", false, "true para já começar a cozinhar")]),
    ("perfil", "Lê ou muda nome, apelidos, cidade e orçamento do mês.", &[("acao", true, "ler ou mudar"), ("nome", false, "nome"), ("apelidos", false, "separados por vírgula"), ("cidade", false, "cidade"), ("orcamento", false, "em reais")]),
    ("computador", "Como está este computador agora: processador, placa de vídeo, temperaturas, ventoinhas, memória, disco e bateria.", &[]),
    ("lojas_de_jogos", "Os jogos que as lojas instalaram neste computador: o que está baixando ou pede atualização, quais são, quanto espaço ocupam, conquistas, preço de um jogo na Steam e a lista de desejos.", &[("pedido", true, "curto, como: o que está baixando, quais jogos tenho instalados, quanto o Lua Torta ocupa, qual jogo ocupa mais, quantas conquistas tenho no Lua Torta, quanto custa o jogo Lua Torta, minha lista de desejos")]),
    ("tempo_de_jogo", "Quantas horas foram jogadas.", &[("jogo", false, "nome, vazio para os mais jogados")]),
    ("conselhos_do_hardware", "O que vale mudar neste computador, com base nas partidas medidas aqui: undervolt, overclock, ventoinhas, memória, limites e o que cada peça permite. Use sempre que perguntarem disso. Baseie-se só no que ela devolver, diga a medida, o risco e como desfazer, e nunca diga que aplicou: quem aplica é a pessoa.", &[]),
    ("ajustar_box_box", "Muda o volume, o brilho, o Wi-Fi, o Bluetooth ou a música que está tocando, ou o modo do Box Box. Só quando a pessoa pediu isso.", &[("pedido", true, "uma destas frases: abaixa o volume, volume em 30, tira o som, aumenta o brilho, brilho em 50, desliga o Wi-Fi, liga o Bluetooth, que música é essa, pausa a música, continua a música, próxima música, música anterior, modo normal, modo discreto, modo economia")]),
    (term::PLUG, "Pede para rodar um comando no terminal, na conta da pessoa: PowerShell no Windows, bash no Linux e no Mac. Ela vê o comando inteiro e decide; o resultado aparece para ela depois. Use só quando nenhuma outra ferramenta resolve. Comando curto, legível, sem apelidos nem truques. Nunca de administrador.", &[("comando", true, "o comando completo"), ("para_que", true, "o que ele faz, em uma frase simples"), ("pasta", false, "caminho completo de onde rodar, vazio é a pasta da pessoa")]),
    ("usar_computador", "Abre programas e sites, clica, escreve e navega no computador da pessoa. Use quando o pedido for para fazer algo na tela, ou para saber o que está dentro de um programa ou da internet.", &[("tarefa", true, "o pedido completo, com todos os detalhes")]),
];

/// What is only in the program with the window, and what it is called.
pub const ELSEWHERE: &[(&str, &str)] = &[
    ("casa", "a casa inteligente"),
    ("rede_e_cameras", "o que é da rede de casa e das câmeras"),
];

fn known(name: &str) -> bool {
    TABLE.iter().any(|t| t.0 == name) || ELSEWHERE.iter().any(|t| t.0 == name)
}

/// How the tools are told to the AI. `careful`: with the one that says first what makes a work good. `shell`: the person lets commands be
/// offered.
pub fn listed(windows: bool, careful: bool, shell: bool) -> String {
    told(windows, |name| (careful || name != craft::TOOL) && (shell || name != term::PLUG))
}

/// The same for one part of a request: what is of the whole request is not there.
pub fn listed_for_a_part(windows: bool) -> String {
    told(windows, |name| !WHOLE.contains(&name))
}

/// What only the whole request can do.
pub const WHOLE: [&str; 9] = [craft::TOOL, term::PLUG, "escrever_email", "criar_meta", "dividir_em_partes", "agendar_tarefa", "usar_computador", "mexer_em_arquivos", "editar_planilha"];

fn told(windows: bool, has: impl Fn(&str) -> bool) -> String {
    let mut s = "Para usar ferramentas, responda só com as chamadas, uma por linha, sem mais nada, assim:\nanotar {\"texto\": \"comprar pilhas\"}\nO que elas devolverem chega a você, e só então você responde à pessoa. O campo com * não pode faltar.".to_owned();
    for (name, what, fields) in TABLE.iter().filter(|t| has(t.0)) {
        s += &format!("\n- {name}: {what}");
        for (i, (field, must, about)) in fields.iter().enumerate() {
            s += &format!("{} {field}{}: {about}", if i == 0 { " Campos:" } else { ";" }, if *must { "*" } else { "" });
        }
        s += if fields.is_empty() { "" } else { "." };
    }
    s + "\nIsto não existe aqui, " + if windows { "só no programa com janela" } else { "só no Box Box para Windows" } + ": casa inteligente, câmeras. Se pedirem, diga isso em uma frase."
}

/// The answer to a call of something that this one does not have. None: it has it, or nobody does.
pub fn elsewhere(name: &str, windows: bool) -> Option<String> {
    let what = ELSEWHERE.iter().find(|t| t.0 == name)?.1;
    Some(if windows { format!("Isso não existe aqui: {what} fica no programa com janela. Diga isso à pessoa em uma frase.") } else { format!("Isso não existe neste sistema: {what} só tem no Box Box para Windows. Diga isso à pessoa em uma frase.") })
}

pub type Call = (String, Json);

fn map() -> Json {
    Json::Map(Vec::new())
}

/// The call that a text is. None when it is an ordinary answer.
pub fn meant(text: &str) -> Option<Call> {
    if let Some(tag) = rx!(r"(?s)<function=([a-z_]{3,40})>(.*?)(?:</function>|$)").caps(text) {
        let (name, mut with) = (group(&tag, 1), map());
        for p in rx!(r"(?s)<parameter=([a-z_]+)>(.*?)(?:</parameter>|(?=<parameter=)|$)").all(group(&tag, 2)) {
            with.put(group(&p, 1), Json::Text(group(&p, 2).trim().to_owned()));
        }
        return known(name).then(|| (name.to_owned(), with));
    }
    let t = rx!(r"</?tool_call>|```(?:json)?").swap(text, "");
    let t = t.trim();
    let loose = rx!(r#"^([a-z_]{3,40})\s*\(\s*([a-z_]+)\s*[:=]\s*("(?:[^"\\]|\\.)*")\s*\)\.?$"#).caps(t).map(|m| format!("{} {{\"{}\":{}}}", group(&m, 1), group(&m, 2), group(&m, 3)));
    let t = loose.unwrap_or_else(|| t.to_owned());
    let m = rx!(r"(?s)^([a-z_]{3,40})?\s*[:(]?\s*(\{.*\})\s*\)?$").caps(&t)?;
    let body = Json::read(group(&m, 2)).filter(|b| matches!(b, Json::Map(_)))?;
    let (name, with) = match group(&m, 1) {
        "" => (body.get("name")?.str()?.to_owned(), body.get("arguments")?.clone()),
        name => (name.to_owned(), body),
    };
    (known(&name) && matches!(with, Json::Map(_))).then_some((name, with))
}

/// All the calls of an answer: the whole of it is one, or each line is. An answer that only speaks of a tool has none.
pub fn calls(text: &str) -> Vec<Call> {
    let text = text.rsplit("</think>").next().unwrap_or(text);
    if let Some(one) = bare(text) {
        return vec![one];
    }
    if let Some(one) = meant(text).filter(|_| text.matches("<function=").count() < 2) {
        return vec![one];
    }
    if text.contains("<function=") {
        return text.split_inclusive("</function>").filter_map(meant).take(MOST).collect();
    }
    let lines: Vec<&str> = text.lines().map(|l| l.trim().trim_start_matches(['-', '*', '•', ' ']).trim_matches('`')).filter(|l| !l.is_empty() && !matches!(*l, "json" | "<tool_call>" | "</tool_call>")).collect();
    // Said before or after them, a sentence is not a reason to do nothing.
    let l: Vec<Call> = lines.iter().filter_map(|l| meant(l)).take(MOST).collect();
    if !l.is_empty() && (l.len() * 2 >= lines.len() || lines.last().is_some_and(|l| meant(l).is_some())) { l } else { Vec::new() }
}

/// How many calls of one answer are done.
const MOST: usize = 6;

/// A tool without fields is called only by its name.
fn bare(text: &str) -> Option<Call> {
    let t = text.trim().trim_matches('`').trim_end_matches("()").trim_end_matches("{}").trim();
    matches!(t, "computador" | "conselhos_do_hardware" | "tarefas_agendadas").then(|| (t.to_owned(), map()))
}

// ---- exact arithmetic with functions: 1500*(1+0.01)^12, sqrt(2), 18%

struct Sum<'s> {
    s: &'s [u8],
    at: usize,
    deep: usize,
}

/// How long and how deep an account may be. What an AI writes cannot fill the stack.
const LONG: usize = 400;
const DEEP: usize = 60;

pub fn eval(text: &str) -> Option<f64> {
    let mut s = plain(text).replace('×', "*").replace('÷', "/").replace("**", "^").replace(' ', "");
    if s.contains(',') && !rx!(r"\(\d+,|,\d+\)").hit(&s) {
        s = s.replace('.', "").replace(',', ".");
    }
    let mut t = String::new();
    let mut at = 0;
    for c in rx!(r"(\d+(?:\.\d+)?)%").all(&s) {
        let Some(m) = c.get(0) else { continue };
        t = t + &s[at..m.start()] + &format!("({}/100)", group(&c, 1));
        at = m.end();
    }
    t += &s[at..];
    if t.len() > LONG {
        return None;
    }
    let mut r = Sum { s: t.as_bytes(), at: 0, deep: 0 };
    let v = r.sum()?;
    (r.at == t.len() && v.is_finite() && rx!(r"[+\-*/^(]").hit(&t)).then_some(v)
}

impl Sum<'_> {
    fn next(&self) -> u8 {
        self.s.get(self.at).copied().unwrap_or(0)
    }

    fn takes(&mut self, c: u8) -> bool {
        let yes = self.next() == c;
        self.at += usize::from(yes);
        yes
    }

    fn sum(&mut self) -> Option<f64> {
        let mut v = self.times()?;
        loop {
            if self.takes(b'+') {
                v += self.times()?;
            } else if self.takes(b'-') {
                v -= self.times()?;
            } else {
                return Some(v);
            }
        }
    }

    fn times(&mut self) -> Option<f64> {
        let mut v = self.power()?;
        loop {
            if self.takes(b'*') {
                v *= self.power()?;
            } else if self.takes(b'/') {
                v /= Some(self.power()?).filter(|b| *b != 0.0)?;
            } else {
                return Some(v);
            }
        }
    }

    fn power(&mut self) -> Option<f64> {
        if self.takes(b'-') {
            return self.power().map(|v| -v);
        }
        let v = self.atom()?;
        if self.takes(b'^') { Some(v.powf(self.power()?)) } else { Some(v) }
    }

    fn word(&mut self, of: fn(&u8) -> bool) -> String {
        let from = self.at;
        self.at += self.s[from..].iter().take_while(|c| of(c)).count();
        String::from_utf8_lossy(&self.s[from..self.at]).into_owned()
    }

    fn atom(&mut self) -> Option<f64> {
        if self.takes(b'(') {
            self.deep += 1;
            let v = if self.deep > DEEP { None } else { self.sum() }?;
            self.deep -= 1;
            return self.takes(b')').then_some(v);
        }
        let n = self.word(|c| c.is_ascii_digit() || *c == b'.');
        if !n.is_empty() {
            return n.parse().ok();
        }
        let f = self.word(u8::is_ascii_alphanumeric);
        match f.as_str() {
            "pi" => return Some(std::f64::consts::PI),
            "e" => return Some(std::f64::consts::E),
            "" => return None,
            _ if self.next() != b'(' => return None,
            _ => {}
        }
        let x = self.atom()?;
        Some(match f.as_str() {
            "sqrt" | "raiz" => x.sqrt(),
            "sin" | "sen" => x.sin(),
            "cos" => x.cos(),
            "tan" | "tg" => x.tan(),
            "log" | "log10" => x.log10(),
            "ln" => x.ln(),
            "abs" => x.abs(),
            "round" => x.round(),
            "ceil" => x.ceil(),
            "floor" => x.floor(),
            _ => return None,
        })
    }
}

/// With a comma and points between the thousands, eight digits after it at most: "1.690,23754522".
pub fn written(v: f64) -> String {
    // Fifteen digits are the ones that count; what is after them is only noise.
    let s = format!("{:.14e}", v.abs());
    let (digits, power) = s.split_once('e').unwrap_or((&s, "0"));
    let mut l: Vec<u8> = digits.bytes().filter(u8::is_ascii_digit).map(|c| c - b'0').collect();
    let mut whole = power.parse::<i64>().unwrap_or(0) + 1;
    if whole < 1 {
        l.splice(0..0, std::iter::repeat_n(0, usize::try_from(1 - whole).unwrap_or(0).min(400)));
        whole = 1;
    }
    let keep = usize::try_from(whole).unwrap_or(1) + 8;
    if l.len() > keep {
        let up = l[keep] >= 5;
        l.truncate(keep);
        let mut i = keep;
        while up && i > 0 {
            i -= 1;
            l[i] = (l[i] + 1) % 10;
            if l[i] != 0 {
                break;
            }
            if i == 0 {
                l.insert(0, 1);
                whole += 1;
            }
        }
    }
    let whole = usize::try_from(whole).unwrap_or(1);
    l.resize(l.len().max(whole), 0);
    let mut out = String::new();
    for (i, d) in l[..whole].iter().enumerate() {
        if i > 0 && (whole - i).is_multiple_of(3) {
            out.push('.');
        }
        out.push(char::from(b'0' + d));
    }
    let after: String = l[whole..].iter().map(|d| char::from(b'0' + d)).collect();
    let after = after.trim_end_matches('0');
    let some = l.iter().any(|d| *d != 0);
    let sign = if v < 0.0 && some { "-" } else { "" };
    if after.is_empty() { format!("{sign}{out}") } else { format!("{sign}{out},{after}") }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn many_calls_and_none() {
        let l = calls("clima {\"cidade\": \"Lua Torta\"}\nanotar {\"texto\": \"levar capa\"}");
        assert_eq!(l.iter().map(|c| c.0.as_str()).collect::<Vec<_>>(), ["clima", "anotar"]);
        assert_eq!(calls("<think>uso clima {}</think>Está sol."), []);
        assert_eq!(calls("Vou ver.\n```\nclima {\"dias\": 2}\n```").len(), 1);
        assert_eq!(calls("Você pode usar assim:\nanotar {\"texto\": \"x\"}\nE depois disso eu guardo a nota para você.\nQuer que eu faça?"), []);
        assert_eq!(calls("<function=clima></function><function=anotar><parameter=texto>oi</parameter></function>").len(), 2);
        assert!(calls("apagar_tudo {\"x\": 1}").is_empty() && bare("`computador`").is_some() && bare("computador lento").is_none());
    }

    #[test]
    fn an_account_cannot_fill_the_stack() {
        assert!(eval(&"-".repeat(200_000)).is_none() && eval(&"(".repeat(300)).is_none() && eval(&format!("{}1", "-".repeat(300))).is_some());
        assert_eq!((written(1e21).len(), written(-0.000_000_000_1), written(999.999_999_999)), (29, "0".to_owned(), "1.000".to_owned()));
    }

    /// Each tool has one place where it is told, and none is in both lists.
    #[test]
    fn every_tool_is_told_once() {
        let all = listed(false, true, true);
        for (name, ..) in TABLE {
            assert!(all.matches(&format!("\n- {name}: ")).count() == 1 && elsewhere(name, true).is_none(), "{name}");
        }
        assert!(ELSEWHERE.iter().all(|e| elsewhere(e.0, false).is_some_and(|s| s.contains("Windows")) && elsewhere(e.0, true).is_some_and(|s| s.contains("janela"))));
        assert!(all.contains("Box Box para Windows") && listed(true, false, false).contains("programa com janela") && !listed(true, false, false).contains(craft::TOOL));
        assert!(!listed(true, true, false).contains("\n- terminal: ") && !listed_for_a_part(false).contains("\n- terminal: "));
    }
}
