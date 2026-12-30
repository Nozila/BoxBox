//! What the agent never does, and what it only does after a yes. The same rules as `Guard` in src/Agent.cs, checked
//! against the same cases in `nucleo/casos`. No window, no file and no network: everything it needs comes in the call.
#![forbid(unsafe_code)]

pub mod address;
pub mod bar;
pub mod guard;
pub mod patterns;
pub mod text;

pub use guard::{Answer, Question, Sight, Spot, Step, Verdict};
