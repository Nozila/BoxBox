//! An open line to a program of the system that answers in pieces, as the X server does.
use std::io::{ErrorKind, Read, Write};
use std::path::Path;
use std::time::Instant;

pub(crate) trait Wire: Read + Write + Send {}
impl<T: Read + Write + Send> Wire for T {}

/// Opens the socket with this path.
#[cfg(unix)]
pub(crate) fn open(path: &Path) -> std::io::Result<Box<dyn Wire>> {
    use std::time::Duration;
    let line = std::os::unix::net::UnixStream::connect(path)?;
    line.set_read_timeout(Some(Duration::from_millis(100)))?;
    line.set_write_timeout(Some(Duration::from_secs(5)))?;
    Ok(Box::new(line))
}

#[cfg(not(unix))]
pub(crate) fn open(_path: &Path) -> std::io::Result<Box<dyn Wire>> {
    Err(ErrorKind::Unsupported.into())
}

/// What came and was not read yet is kept, so that nothing is lost when the time is over in the middle of an answer. It does not
/// look at the stop button: a button of the mouse that is down has to go up also after it.
pub(crate) struct Pipe {
    line: Box<dyn Wire>,
    had: Vec<u8>,
}

impl Pipe {
    pub(crate) fn new(line: Box<dyn Wire>) -> Pipe {
        Pipe { line, had: Vec::new() }
    }

    pub(crate) fn send(&mut self, what: &[u8]) -> Result<(), String> {
        self.line.write_all(what).and_then(|()| self.line.flush()).map_err(|e| format!("a ligação com a tela caiu: {e}"))
    }

    /// Waits until so many bytes are there. false when the time is over.
    pub(crate) fn wait(&mut self, many: usize, until: Instant) -> Result<bool, String> {
        let mut piece = [0; 32 * 1024];
        while self.had.len() < many {
            match self.line.read(&mut piece) {
                Ok(0) => return Err("a tela fechou a ligação".to_owned()),
                Ok(n) => self.had.extend_from_slice(&piece[..n]),
                Err(e) if matches!(e.kind(), ErrorKind::Interrupted | ErrorKind::WouldBlock | ErrorKind::TimedOut) => {
                    if Instant::now() >= until {
                        return Ok(false);
                    }
                }
                Err(e) => return Err(format!("a ligação com a tela caiu: {e}")),
            }
        }
        Ok(true)
    }

    /// What is there, without taking it.
    pub(crate) fn had(&self) -> &[u8] {
        &self.had
    }

    /// Takes the first bytes.
    pub(crate) fn take(&mut self, many: usize) -> Vec<u8> {
        let rest = self.had.split_off(many.min(self.had.len()));
        std::mem::replace(&mut self.had, rest)
    }
}

/// The number that begins at this byte, the smallest part first. 0 when it is not there.
pub(crate) fn two(b: &[u8], at: usize) -> u16 {
    b.get(at..at + 2).map_or(0, |b| u16::from_le_bytes([b[0], b[1]]))
}

pub(crate) fn four(b: &[u8], at: usize) -> u32 {
    b.get(at..at + 4).map_or(0, |b| u32::from_le_bytes([b[0], b[1], b[2], b[3]]))
}

#[cfg(test)]
pub(crate) mod tests {
    use super::*;
    use std::time::Duration;

    /// The other side of the line: it gets what was sent and gives back what it answers.
    pub(crate) type Other = Box<dyn FnMut(&[u8]) -> Vec<u8> + Send>;

    /// A line that is not one. What is answered comes in small pieces, as it does in a real one.
    struct Paper {
        other: Other,
        answers: Vec<u8>,
    }

    impl Read for Paper {
        fn read(&mut self, to: &mut [u8]) -> std::io::Result<usize> {
            if self.answers.is_empty() {
                std::thread::sleep(Duration::from_millis(1));
                return Err(ErrorKind::WouldBlock.into());
            }
            let n = to.len().min(self.answers.len()).min(700);
            to[..n].copy_from_slice(&self.answers[..n]);
            self.answers.drain(..n);
            Ok(n)
        }
    }

    impl Write for Paper {
        fn write(&mut self, what: &[u8]) -> std::io::Result<usize> {
            let said = (self.other)(what);
            self.answers.extend(said);
            Ok(what.len())
        }
        fn flush(&mut self) -> std::io::Result<()> {
            Ok(())
        }
    }

    pub(crate) fn paper(other: Other) -> Box<dyn Wire> {
        Box::new(Paper { other, answers: Vec::new() })
    }

    #[test]
    fn what_came_in_pieces_is_joined_and_nothing_is_lost() {
        let mut p = Pipe::new(paper(Box::new(|w| w.iter().map(|b| b + 1).collect())));
        p.send(&[1; 1000]).expect("sent");
        let soon = || Instant::now() + Duration::from_millis(5);
        assert_eq!((p.wait(900, soon()), p.take(900).len()), (Ok(true), 900));
        assert_eq!((p.wait(200, soon()), p.had().len()), (Ok(false), 100));
        assert_eq!((two(&[0, 1, 2], 1), four(&[1, 0, 0, 0], 0), four(&[1], 0)), (0x201, 1, 0));
    }
}
