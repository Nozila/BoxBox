//! What Box Box asks of the system it runs on. This is the only box of the core where `unsafe` is allowed, each time with the
//! reason why it is fine; the others forbid it.
#[cfg(unix)]
pub mod line;
pub mod desk;
pub mod hush;
pub mod machine;
pub mod place;
pub mod process;
pub mod random;
pub mod registry;
pub mod signal;
pub mod trash;
pub mod turn;
pub mod vault;
