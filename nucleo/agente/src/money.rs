//! Money as people speak of it, "gastei 40 no uber", "quanto gastei esse mês", "apaga o último gasto": `Purse` of
//! src/Talk.cs.
use crate::clock::Moment;
use crate::lists::{line, without};
use crate::rx::rx;
use crate::talk::{cash, is_in, join, one_of, read, upper, Word};
use boxbox_guarda::text::{plain, words};
use rust_decimal::Decimal;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Period {
    Today,
    Yesterday,
    Week,
    Month,
    LastMonth,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Order {
    Spend { value: Decimal, title: String, group: &'static str },
    Earn { value: Decimal, title: String },
    Sum { period: Period, group: Option<&'static str> },
    Undo,
    Budget(Decimal),
}

/// Each group and the words that put something in it.
const GROUPS: [(&str, &str); 11] = [
    ("Transporte", "uber,99,taxi,gasolina,combustivel,etanol,alcool,posto,onibus,metro,trem,estacionamento,pedagio,passagem,bilhete,corrida,ipva,oficina,mecanico,lava jato,lyft,cab,fuel,petrol,bus,train,subway,parking,toll,flight,mechanic,car wash"),
    ("Mercado", "mercado,supermercado,feira,acougue,hortifruti,sacolao,atacadao,assai,groceries,grocery,supermarket,butcher,costco,walmart"),
    ("Alimentação", "almoco,jantar,janta,lanche,ifood,restaurante,padaria,cafe,pizza,hamburguer,sushi,marmita,delivery,acai,sorvete,comida,cafezinho,rappi,lunch,dinner,breakfast,snack,snacks,restaurant,bakery,coffee,burger,food,takeout,ice cream,doordash"),
    ("Casa e contas", "aluguel,condominio,luz,energia,agua,gas,internet,iptu,faxina,diarista,conta de,rent,mortgage,electricity,power bill,water bill,cleaning"),
    ("Saúde", "farmacia,remedio,medico,consulta,dentista,exame,plano de saude,academia,terapia,psicologo,pharmacy,medicine,doctor,dentist,gym,therapy"),
    ("Assinaturas", "netflix,spotify,amazon prime,prime,disney,hbo,max,youtube,icloud,assinatura,chatgpt,celular,plano,game pass,gamepass,subscription,phone bill"),
    ("Jogos", "jogo,jogos,steam,epic,skin,dlc,xbox,playstation,game,games,nintendo"),
    ("Lazer", "cinema,bar,show,cerveja,balada,ingresso,viagem,hotel,festa,role,chopp,movie,movies,beer,concert,ticket,tickets,trip,party"),
    ("Compras", "roupa,tenis,sapato,loja,shopee,shein,mercado livre,presente,camisa,calca,eletronico,mouse,teclado,headset,ssd,clothes,shoes,shirt,pants,gift,amazon,keyboard,monitor"),
    ("Educação", "curso,escola,faculdade,livro,mensalidade,material,course,school,college,book,books,tuition"),
    ("Pets", "racao,veterinario,pet shop,petshop,banho e tosa,vet,pet food"),
];
const OTHER: &str = "Outros";

/// The names of the groups, for the test of the English.
#[cfg(test)]
pub(crate) fn groups() -> impl Iterator<Item = &'static str> {
    GROUPS.iter().map(|g| g.0).chain([OTHER, "Entrada"])
}

/// The group of something that was bought.
pub fn guess(text: &str) -> &'static str {
    let all = format!(" {} ", words(text).join(" "));
    let has = |w: &str| all.contains(&format!(" {w} "));
    if has("mercado livre") {
        return "Compras";
    }
    if has("plano de saude") {
        return "Saúde";
    }
    GROUPS.iter().find(|g| g.1.split(',').any(has)).map_or(OTHER, |g| g.0)
}

/// The group that a question names.
fn named(text: &str) -> Option<&'static str> {
    let all = format!(" {} ", plain(text));
    let own = GROUPS.iter().find(|g| all.contains(&format!(" {} ", plain(g.0)))).map(|g| g.0);
    own.or_else(|| Some(guess(text)).filter(|g| *g != OTHER))
}

const SKIP: &str = "no na nos nas em de do da dos das com pro pra para pelo pela o a os as um uma uns umas reais real r$ conto contos pila pilas por hoje ontem agora ai so centavos centavo";

const OWN: &str = "orcamento meu minha o a novo do da de no em para pra pro por este esse deste desse neste nesse mes mensal cada todo e ser vai seja fica sera agora hoje quero queria coloca coloque bota bote poe define defina muda mude ajusta ajuste marca marque troca troque anota anote limite total gastos meus com reais real r$ conto contos pila favor";

/// The whole sentence is about the budget of the month. "uma planilha para a reforma com orçamento de 8 mil" speaks of
/// another one, and must not change this.
fn whole(t: &[Word], from: usize, to: usize) -> bool {
    t.iter().enumerate().all(|(i, w)| (from..to).contains(&i) || !w.n.starts_with(char::is_alphanumeric) || is_in(&w.n, OWN))
}

/// None when it is not about money.
pub fn parse(text: &str) -> Option<Order> {
    let mut t = read(text);
    t.retain(|w| w.raw != "?" && w.raw != ",");
    without(&mut t, "eu hoje ontem agora ja acabei de pode");
    if t.is_empty() {
        return None;
    }
    let all = line(&t);
    if one_of(&t, 0, "apaga apague cancela cancele tira desfaz remove") && rx!(r"ultim[oa] (gasto|lancamento|despesa|entrada)").hit(&all) {
        return Some(Order::Undo);
    }
    let amount = cash(&t).filter(|(v, _, _)| *v > Decimal::ZERO);
    if let Some((v, _, _)) = amount.filter(|(_, from, to)| all.contains("orcamento") && !all.starts_with("quanto") && whole(&t, *from, *to)) {
        return Some(Order::Budget(v));
    }
    if rx!(r"^(quanto (que )?(eu )?(ja )?gastei|meus gastos|total de gastos|quanto foi .*gast)").hit(&all) {
        let of = t.iter().position(|w| is_in(&w.n, "com no na de em"));
        return Some(Order::Sum { period: period(&all), group: of.and_then(|i| named(&join(&t, i + 1, t.len()))) });
    }
    let earn = one_of(&t, 0, "recebi receber ganhei ganhar entrou caiu vendi vender");
    if !earn && !one_of(&t, 0, "gastei gastar paguei pagar comprei comprar torrei deixei investi doei transferi passei") {
        return None;
    }
    let (value, from, to) = amount.filter(|(v, _, _)| *v < Decimal::from(10_000_000))?;
    // "passei 3 horas jogando" is time, not money.
    if one_of(&t, to, "hora horas h minuto minutos min dia dias semana semanas mes meses ano anos vezes fps kg quilos pontos partidas") {
        return None;
    }
    let mut name = clean(&t, to, t.len());
    if name.is_empty() && from > 1 {
        name = clean(&t, 1, from);
    }
    if earn {
        let title = if name.is_empty() { "Entrada".to_owned() } else { upper(&name) };
        return Some(Order::Earn { value, title });
    }
    let group = guess(if name.is_empty() { text } else { &name });
    let title = if name.is_empty() { group.to_owned() } else { upper(&name) };
    Some(Order::Spend { value, title, group })
}

fn period(all: &str) -> Period {
    if all.contains("mes passado") {
        Period::LastMonth
    } else if all.contains("ontem") {
        Period::Yesterday
    } else if all.contains("hoje") {
        Period::Today
    } else if all.contains("semana") {
        Period::Week
    } else {
        Period::Month
    }
}

/// At most five words, without the small ones around them.
fn clean(t: &[Word], mut from: usize, mut to: usize) -> String {
    while from < to && one_of(t, from, SKIP) {
        from += 1;
    }
    while to > from && one_of(t, to - 1, SKIP) {
        to -= 1;
    }
    join(t, from, to.min(from + 5))
}

/// First instant in and first instant out of a period.
pub fn range(period: Period, now: Moment) -> Option<(Moment, Moment)> {
    const DAY: i64 = 86_400;
    let d = now.midnight();
    let (year, month, _) = now.date();
    let first = |y: i64, m: i64| Moment::new(y, m, 1, 0, 0);
    let after = if month == 12 { first(year + 1, 1) } else { first(year, month + 1) };
    let before = if month == 1 { first(year - 1, 12) } else { first(year, month - 1) };
    Some(match period {
        Period::Today => (d, d.plus(DAY)),
        Period::Yesterday => (d.plus(-DAY), d),
        Period::Week => {
            let sunday = d.plus(-DAY * d.weekday());
            (sunday, sunday.plus(7 * DAY))
        }
        Period::Month => (first(year, month)?, after?),
        Period::LastMonth => (before?, first(year, month)?),
    })
}
