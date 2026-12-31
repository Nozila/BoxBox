//! Puts a value in a field. Who types is this side, and before each letter it looks again at where it is: a page that changes in the middle
//! gets the letters that already went, and not one more.
use crate::chest::Account;
use crate::cover::Area;
use crate::fault::{Fault, Result};
use crate::fields::Secret;
use crate::place::{Address, Place};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum What {
    User,
    Password,
    Code,
}

impl What {
    pub fn of(word: &str) -> Option<What> {
        [What::User, What::Password, What::Code].into_iter().find(|w| w.word() == word)
    }
    pub fn word(self) -> &'static str {
        match self {
            What::User => "usuario",
            What::Password => "senha",
            What::Code => "codigo",
        }
    }
}

/// The field that will receive the letters.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Field {
    /// The same one always has the same name, and another never has it.
    pub id: String,
    /// It shows dots in the place of letters.
    pub hidden: bool,
    pub area: Area,
}

/// The eyes and the fingers. What they say comes from the system and from the browser, never from what is written in the page.
pub trait Hands {
    fn place(&mut self) -> Option<Place>;
    /// Where the keyboard is now.
    fn field(&mut self) -> Option<Field>;
    fn put(&mut self, letter: char) -> bool;
}

/// Whether the account is of this place.
pub fn belongs(a: &Account, place: &Place) -> Result<()> {
    let good = match place {
        Place::App(app) if app.signer.is_empty() => return Err(Fault::NoPlace),
        Place::App(app) => a.apps.iter().any(|x| x.fits(app)),
        Place::Page { browser, .. } if !browser.browser() => return Err(Fault::NoPlace),
        Place::Page { top, frame, .. } => {
            let (Some(top), Some(frame)) = (Address::read(top), Address::read(frame)) else { return Err(Fault::NoPlace) };
            // The page of another with a piece of this one inside is how a click is stolen, and the other way round is an advertisement.
            [top, frame].iter().all(|w| a.sites.iter().any(|s| s.fits(w)))
        }
    };
    if good { Ok(()) } else { Err(Fault::NewPlace) }
}

/// Whether the field is one for this. One that has no size is not seen by the person either, and could not be covered in the picture.
pub(crate) fn takes(what: What, field: &Field) -> Result<()> {
    let kind = what == What::Code || (what == What::Password) == field.hidden;
    if kind && !field.id.is_empty() && field.area.wide > 0 && field.area.high > 0 { Ok(()) } else { Err(Fault::WrongField) }
}

/// Looks at everything that has to be right before the value is even opened.
pub(crate) fn ready(a: &Account, what: What, hands: &mut dyn Hands) -> Result<(Place, Field)> {
    let place = hands.place().ok_or(Fault::NoPlace)?;
    belongs(a, &place)?;
    let field = hands.field().ok_or(Fault::WrongField)?;
    takes(what, &field)?;
    Ok((place, field))
}

pub(crate) fn type_(value: &Secret, place: &Place, field: &Field, hands: &mut dyn Hands) -> Result<()> {
    for letter in value.text().ok_or(Fault::Broken)?.chars() {
        // An enter or a tab would leave the field, and the rest would go to the next one.
        if letter.is_control() {
            return Err(Fault::BadRequest);
        }
        let same = hands.place().as_ref() == Some(place) && hands.field().is_some_and(|f| f.id == field.id && f.hidden == field.hidden);
        if !same || !hands.put(letter) {
            return Err(Fault::Moved);
        }
    }
    Ok(())
}
