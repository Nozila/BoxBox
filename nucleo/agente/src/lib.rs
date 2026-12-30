//! What the agent understands and checks without any AI. The same answers as the C#, checked against the same cases in
//! `nucleo/casos`. No window, no file, no network and no clock: the time comes in the call.
#![forbid(unsafe_code)]

pub mod agent;
pub mod apps;
pub mod carry;
pub mod checks;
pub mod clock;
pub mod course;
pub mod detour;
pub mod direct;
pub mod done;
pub mod fake;
pub mod focus;
pub mod form;
pub mod hands;
pub mod hope;
pub mod inquiry;
pub mod json;
pub mod keen;
pub mod lab;
pub mod lists;
pub mod method;
pub mod mind;
pub mod money;
pub mod native;
pub mod near;
pub mod news;
pub mod page;
pub mod parts;
pub mod places;
pub mod preview;
pub mod proofs;
pub mod ranks;
pub mod recall;
pub mod reflex;
pub mod routine;
pub mod runner;
pub mod sight;
pub mod steps;
pub mod strokes;
pub mod sums;
pub mod talk;
mod peek;
mod prompts;
mod rx;
