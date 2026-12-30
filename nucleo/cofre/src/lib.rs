//! The chest of accounts: a name, where it is used, a user, a password, a code of six digits, notes and keys of services.
//!
//! Whoever uses an account has only its nickname. The value is put where it belongs by this side, after checking where that really is:
//! in a page (`fill`), in a request to a service (`send`, `wire`) or in what another program sends (`door`). What it does not do is in
//! docs/COFRE.md, and that part matters as much as this one.
pub mod chest;
pub mod consent;
pub mod cover;
pub mod door;
pub mod fault;
pub mod fields;
pub mod fill;
#[cfg(windows)]
pub mod here;
pub mod keeper;
pub mod locks;
pub mod log;
pub mod place;
#[cfg(test)]
mod proofs;
pub mod qr;
pub mod scrub;
pub mod seal;
pub mod send;
pub mod serve;
pub mod totp;
pub mod wire;
