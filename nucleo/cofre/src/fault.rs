//! Why it was not done. Never with a value inside: what is written here may go to a log or to an AI.
use std::fmt;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Fault {
    /// The key is another one, or somebody changed the file. It is not possible to tell one from the other.
    Broken,
    /// Made by a newer version.
    Newer,
    Locked,
    NotThere,
    Already,
    /// The person has to confirm, and this was not confirmed, or it is late, or it was for another thing.
    Unconfirmed,
    /// Only the person does this, whatever is said in a page or in a request.
    OnlyPerson,
    /// The account is not used in this place. The person can add it.
    NewPlace,
    /// The place cannot be known for sure.
    NoPlace,
    /// This program did not get a yes for this account.
    NotGranted,
    /// It is not a field for this.
    WrongField,
    /// The page or the field changed in the middle.
    Moved,
    /// The address is not one that goes closed to the right server.
    BadAddress,
    BadRequest,
    /// The answer came in a way that could not be looked at, and was not given.
    Opaque,
    Weak,
    TooSoon,
    TooBig,
    Net,
    /// The server did not prove who it is.
    Tls,
    Disk,
    System(i32),
}

pub type Result<T> = std::result::Result<T, Fault>;

impl Fault {
    pub fn word(self) -> &'static str {
        match self {
            Fault::Broken => "quebrado",
            Fault::Newer => "mais-novo",
            Fault::Locked => "trancado",
            Fault::NotThere => "nao-existe",
            Fault::Already => "ja-existe",
            Fault::Unconfirmed => "sem-confirmar",
            Fault::OnlyPerson => "so-a-pessoa",
            Fault::NewPlace => "lugar-novo",
            Fault::NoPlace => "sem-lugar",
            Fault::NotGranted => "sem-permissao",
            Fault::WrongField => "campo-errado",
            Fault::Moved => "mudou-no-meio",
            Fault::BadAddress => "endereco",
            Fault::BadRequest => "pedido",
            Fault::Opaque => "resposta-fechada",
            Fault::Weak => "fraca",
            Fault::TooSoon => "espere",
            Fault::TooBig => "grande",
            Fault::Net => "rede",
            Fault::Tls => "servidor",
            Fault::Disk => "disco",
            Fault::System(_) => "sistema",
        }
    }
}

impl fmt::Display for Fault {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Fault::System(code) => write!(f, "sistema {code:#x}"),
            other => f.write_str(other.word()),
        }
    }
}

impl std::error::Error for Fault {}

impl From<std::io::Error> for Fault {
    fn from(_: std::io::Error) -> Fault {
        Fault::Disk
    }
}
