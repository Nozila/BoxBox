//! A line to a program of this same computer through which open files also come: that is how the desktop of Linux gives what
//! was copied. The standard library cannot take a file out of a socket yet, so this half of it lives here.
// The sizes that go beside the bytes have other types on Mac, where these casts do something.
#![allow(clippy::unnecessary_cast)]
use std::collections::VecDeque;
use std::fs::File;
use std::io::{self, ErrorKind, Read, Write};
use std::os::fd::{AsFd, AsRawFd, FromRawFd, OwnedFd, RawFd};
use std::os::unix::net::UnixStream;
use std::path::Path;
use std::time::{Duration, Instant};

/// How long one look at the line may take, so that whoever waits can also look at the stop button.
const BEAT: Duration = Duration::from_millis(100);
/// Room for what comes beside the bytes: a little more than a hundred files. More than that is refused.
const SIDE: usize = 64;

#[cfg(target_os = "linux")]
const HOW: libc::c_int = libc::MSG_CMSG_CLOEXEC;
#[cfg(not(target_os = "linux"))]
const HOW: libc::c_int = 0;

/// Who runs this program, as the system counts people.
pub fn me() -> u32 {
    // SAFETY: it takes nothing, touches no memory of ours and never fails.
    unsafe { libc::geteuid() }
}

/// An open file that came through the line.
#[derive(Debug)]
pub struct Gift(OwnedFd);

impl Gift {
    /// Everything that is in it, up to `most` bytes and for no longer than `time`: whoever is on the other side may never end.
    pub fn drain(self, most: usize, time: Duration) -> io::Result<Vec<u8>> {
        let (until, mut file) = (Instant::now() + time, File::from(self.0));
        let (mut all, mut piece) = (Vec::new(), vec![0; 64 * 1024]);
        loop {
            let left = until.saturating_duration_since(Instant::now());
            if left.is_zero() {
                return Err(ErrorKind::TimedOut.into());
            }
            let mut ask = libc::pollfd { fd: file.as_raw_fd(), events: libc::POLLIN, revents: 0 };
            // SAFETY: `ask` is one pollfd that lives through the call, and one is how many it is told there are.
            let ready = unsafe { libc::poll(&mut ask, 1, left.as_millis().clamp(1, 1000) as libc::c_int) };
            if ready < 0 {
                let why = io::Error::last_os_error();
                if why.kind() != ErrorKind::Interrupted {
                    return Err(why);
                }
            }
            if ready <= 0 {
                continue;
            }
            match file.read(&mut piece)? {
                0 => return Ok(all),
                n if all.len() + n > most => return Err(ErrorKind::InvalidData.into()),
                n => all.extend_from_slice(&piece[..n]),
            }
        }
    }
}

#[derive(Debug)]
pub struct Line {
    line: UnixStream,
    gifts: VecDeque<OwnedFd>,
}

impl Line {
    /// The socket with this path.
    pub fn open(path: &Path) -> io::Result<Line> {
        Line::new(UnixStream::connect(path)?)
    }

    /// The socket that has only a name and is in no folder.
    #[cfg(target_os = "linux")]
    pub fn named(name: &[u8]) -> io::Result<Line> {
        use std::os::linux::net::SocketAddrExt;
        Line::new(UnixStream::connect_addr(&std::os::unix::net::SocketAddr::from_abstract_name(name)?)?)
    }

    #[cfg(not(target_os = "linux"))]
    pub fn named(_name: &[u8]) -> io::Result<Line> {
        Err(ErrorKind::Unsupported.into())
    }

    pub fn new(line: UnixStream) -> io::Result<Line> {
        line.set_read_timeout(Some(BEAT))?;
        line.set_write_timeout(Some(Duration::from_secs(5)))?;
        Ok(Line { line, gifts: VecDeque::new() })
    }

    /// The first file that came and was not taken yet. A file never comes after the bytes that speak of it.
    pub fn gift(&mut self) -> Option<Gift> {
        self.gifts.pop_front().map(Gift)
    }

    /// Sends these bytes and one open file with them, as the other side does. How many bytes went.
    pub fn give(&mut self, what: &[u8], gift: &impl AsFd) -> io::Result<usize> {
        let one = gift.as_fd().as_raw_fd();
        let size = size_of::<RawFd>() as libc::c_uint;
        let mut part = libc::iovec { iov_base: what.as_ptr().cast_mut().cast(), iov_len: what.len() };
        let mut side = [0u64; SIDE];
        // SAFETY: a msghdr is numbers and pointers, and all of them may be zero.
        let mut all: libc::msghdr = unsafe { std::mem::zeroed() };
        all.msg_iov = &mut part;
        all.msg_iovlen = 1;
        all.msg_control = side.as_mut_ptr().cast();
        // SAFETY: it only counts.
        all.msg_controllen = unsafe { libc::CMSG_SPACE(size) } as _;
        // SAFETY: `side` is aligned for a cmsghdr and larger than what `msg_controllen` says, so the first header is there and
        // the file fits after it. `part` and `what` live through the call, that only reads them.
        let sent = unsafe {
            let head = libc::CMSG_FIRSTHDR(&all);
            (*head).cmsg_level = libc::SOL_SOCKET;
            (*head).cmsg_type = libc::SCM_RIGHTS;
            (*head).cmsg_len = libc::CMSG_LEN(size) as _;
            libc::CMSG_DATA(head).cast::<RawFd>().write_unaligned(one);
            libc::sendmsg(self.line.as_raw_fd(), &all, 0)
        };
        if sent < 0 { Err(io::Error::last_os_error()) } else { Ok(sent as usize) }
    }
}

impl Read for Line {
    fn read(&mut self, to: &mut [u8]) -> io::Result<usize> {
        let mut part = libc::iovec { iov_base: to.as_mut_ptr().cast(), iov_len: to.len() };
        let mut side = [0u64; SIDE];
        // SAFETY: a msghdr is numbers and pointers, and all of them may be zero.
        let mut all: libc::msghdr = unsafe { std::mem::zeroed() };
        all.msg_iov = &mut part;
        all.msg_iovlen = 1;
        all.msg_control = side.as_mut_ptr().cast();
        all.msg_controllen = size_of_val(&side) as _;
        // SAFETY: both places to write in live through the call and have the sizes that it is told.
        let came = unsafe { libc::recvmsg(self.line.as_raw_fd(), &mut all, HOW) };
        if came < 0 {
            return Err(io::Error::last_os_error());
        }
        // SAFETY: the system filled `side` and left its size in `all`, and these only walk inside of it.
        let mut head = unsafe { libc::CMSG_FIRSTHDR(&all) };
        while !head.is_null() {
            // SAFETY: it is not null, so it is one whole header inside `side`, that is aligned for it.
            let (level, kind, size, data) = unsafe { ((*head).cmsg_level, (*head).cmsg_type, (*head).cmsg_len as usize, libc::CMSG_DATA(head)) };
            if level == libc::SOL_SOCKET && kind == libc::SCM_RIGHTS {
                let many = size.saturating_sub(data as usize - head as usize) / size_of::<RawFd>();
                for i in 0..many {
                    // SAFETY: the header says that so many files are after it. Each is open, new, and of nobody else.
                    let one = unsafe { OwnedFd::from_raw_fd(data.cast::<RawFd>().add(i).read_unaligned()) };
                    #[cfg(not(target_os = "linux"))]
                    // SAFETY: the file is open, and this only says that programs we start do not get it.
                    unsafe {
                        libc::fcntl(one.as_raw_fd(), libc::F_SETFD, libc::FD_CLOEXEC);
                    }
                    self.gifts.push_back(one);
                }
            }
            // SAFETY: the same as the first one.
            head = unsafe { libc::CMSG_NXTHDR(&all, head) };
        }
        if all.msg_flags & libc::MSG_CTRUNC != 0 || self.gifts.len() > SIDE {
            return Err(ErrorKind::InvalidData.into());
        }
        Ok(came as usize)
    }
}

impl Write for Line {
    fn write(&mut self, what: &[u8]) -> io::Result<usize> {
        self.line.write(what)
    }

    fn flush(&mut self) -> io::Result<()> {
        self.line.flush()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn pair() -> (Line, Line) {
        let (a, b) = UnixStream::pair().expect("two sides");
        (Line::new(a).expect("a line"), Line::new(b).expect("a line"))
    }

    #[test]
    fn an_open_file_comes_with_its_bytes() {
        let (mut here, mut there) = pair();
        let (out, mut into) = io::pipe().expect("a pipe");
        there.write_all(b"antes ").expect("sent");
        assert_eq!(there.give(b"com um arquivo", &out).expect("given"), 14);
        drop(out);
        into.write_all("pão da Ana".as_bytes()).expect("written");
        drop(into);
        let (mut all, mut piece) = (Vec::new(), [0; 5]);
        while all.len() < 20 {
            let n = here.read(&mut piece).expect("bytes");
            all.extend_from_slice(&piece[..n]);
        }
        assert_eq!(all, b"antes com um arquivo");
        let gift = here.gift().expect("a file");
        assert!(here.gift().is_none());
        assert_eq!(gift.drain(100, Duration::from_secs(2)).expect("a text"), "pão da Ana".as_bytes());
    }

    #[test]
    fn nobody_waits_for_ever_and_nothing_is_too_big() {
        let (mut here, mut there) = pair();
        assert!(matches!(here.read(&mut [0; 4]).map_err(|e| e.kind()), Err(ErrorKind::WouldBlock | ErrorKind::TimedOut)));
        let (out, mut into) = io::pipe().expect("a pipe");
        for most in [100, 3] {
            there.give(b"x", &out).expect("given");
            assert_eq!(here.read(&mut [0; 4]).expect("a byte"), 1);
            into.write_all(b"nunca acaba").expect("written");
            let said = here.gift().expect("a file").drain(most, Duration::from_millis(150));
            assert_eq!(said.expect_err("no end").kind(), if most == 3 { ErrorKind::InvalidData } else { ErrorKind::TimedOut });
        }
        drop(there);
        assert_eq!(here.read(&mut [0; 4]).expect("the end"), 0);
    }
}
