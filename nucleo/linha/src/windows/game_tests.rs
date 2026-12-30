//! The same cases of `Library` and `Arbiter` in src/Tests.cs and src/TestsHalls.cs. Every name here is made up.
use super::*;
use std::io::Cursor;

fn nothing() -> Notes<'static> {
    Notes { text: &|_, _, _| None, keys: &|_, _| Vec::new(), epic: [None, None] }
}

/// By the path alone: the disk "Q:" does not exist.
#[test]
fn by_where_it_is() {
    let is = |p: &str| kind(p, &nothing());
    for p in [
        r"Q:\Jogos\Vento\vodka.exe",
        r"Q:\Outra\VODKA.EXE",
        r"Q:\SteamLibrary\steamapps\common\Lua Torta\lua.exe",
        r"Q:\x\steamapps\common\Lua Torta\chrome.exe",
        r"Q:\Epic Games\Lua\bin\lua.exe",
        r"Q:\XboxGames\Vento\Content\vento.exe",
        // A disk that is away: what was known about it stays.
        r"Q:\Jogos\Lua Torta\lua.exe",
    ] {
        assert_eq!(is(p), Kind::Game, "{p}");
    }
    for p in [
        "",
        r"Q:\GTA VI\vodka-launcher.exe",
        r"Q:\Riot Games\Riot Client\RiotClientServices.exe",
        r"Q:\Program Files (x86)\Steam\steam.exe",
        r"Q:\Windows\explorer.exe",
        r"Q:\Windows\System32\a.exe",
        r"Q:\x\steamapps\common\wallpaper_engine\ui32.exe",
        r"Q:\x\chrome.exe",
        r"Q:\x\vlc.exe",
        r"Q:\x\SnippingTool.exe",
        r"Q:\Jogos\Conversa\discord.exe",
        r"Q:\Epic Games\UE_5.3\Engine\editor.exe",
        r"Q:\Epic Games\Launcher\Portal\portal.exe",
    ] {
        assert_eq!(is(p), Kind::Other, "{p}");
    }
    assert_eq!((is(r"Q:\x\jogo.exe"), is(r"Q:\Epic Gamesa\a.exe")), (Kind::Suspect, Kind::Suspect));
}

/// The letter of the disk is not compared: an external one comes back with another.
#[test]
fn by_the_list_of_windows() {
    let notes = Notes {
        text: &|_, key, name| (key.ends_with(r"\b") && name == "MatchedExeFullPath").then(|| r"F:\Lua\LUA.exe".to_owned()),
        keys: &|_, _| vec!["a".to_owned(), "b".to_owned()],
        ..nothing()
    };
    assert_eq!((kind(r"Q:\lua\lua.exe", &notes), kind(r"Q:\outra\lua.exe", &notes)), (Kind::Game, Kind::Suspect));
}

#[test]
fn what_epic_sells() {
    let of = |l: &[&str]| sold(l.iter().copied());
    assert_eq!((of(&["public", "games", "applications"]), of(&["public", "software"]), of(&["engines", "engines/ue"]), of(&["public"]), of(&[])), (1, -1, -1, 0, 0));
    let diary = [
        r#"{"version":1,"entries":4}"#,
        r#"{"installationId":"a","itemId":"i1","dir":"D:/Epic/Lua","complete":false}"#,
        r#"{"installationId":"a","itemId":"i1","dir":"D:/Epic/Lua","complete":true}"#,
        r#"{"installationId":"b","itemId":"i2","dir":"D:/Epic/Azul"}"#,
        r#"{"installationId":"c","itemId":"i3","dir":"D:/Epic/Lua/extra","parentInstallationId":"a"}"#,
        r#"{"installationId":"d","itemId":"i4","dir":"D:/Epic/Foi"}"#,
        r#"{"installationId":"d","deleted":true}"#,
        r#"{"installa"#,
    ];
    let catalog = r#"{"items":{"i1":{"item":{"title":"Lua Torta","categories":[{"path":"games"}]}},"i2":{"item":{"categories":[{"path":"software"}]}}}}"#;
    let all = new(&diary.join("\n"), Json::read(catalog).as_ref());
    assert_eq!(all, [(r"d:\epic\lua".to_owned(), 1), (r"d:\epic\azul".to_owned(), -1)]);
    assert_eq!((new(&diary.join("\n"), None).len(), new("lixo", None).len()), (2, 0));
    let note = r#"{"DisplayName":"Lua Torta","InstallLocation":"D:\\Epic\\Lua\\","AppName":"Lua","MainGameAppName":"Lua","AppCategories":["public","games"]}"#;
    assert_eq!((old(note), old(&note.replace(r#"AppName":"Lua","M"#, r#"AppName":"Roupa","M"#)), old("quebrado")), (Some((r"d:\epic\lua".to_owned(), 1)), None, None));
}

const SHEET: &str = r#"{"gameId":"1","rootGameId":"1","name":"Lua Torta","playTasks":[{"category":"game","path":"bin/lua.exe"},{"category":"tool","path":"ajustes.exe"},{"category":"tool","path":"bin\\lua.exe"}]}"#;

#[test]
fn the_sheet_of_gog() {
    let of = |text: &str, inside: &str| sheet(text, inside).0;
    assert_eq!((of(SHEET, r"bin\lua.exe"), of(SHEET, "ajustes.exe"), of(SHEET, "outro.exe"), of("lixo", "x")), (1, -1, 0, 0));
    assert_eq!(of(&SHEET.replace(r#""rootGameId":"1""#, r#""rootGameId":"2""#), "ajustes.exe"), 0);
}

/// A program of Windows with nothing but the table of what it asks for.
fn program(needs: &[&str]) -> Vec<u8> {
    let mut b = vec![0u8; 4096];
    let mut put = |at: usize, what: &[u8]| b[at..at + what.len()].copy_from_slice(what);
    put(0, b"MZ");
    put(0x3C, &128u32.to_le_bytes());
    put(128, b"PE\0\0");
    put(134, &1u16.to_le_bytes());
    put(148, &240u16.to_le_bytes());
    put(152, &0x20Bu16.to_le_bytes());
    put(272, &0x1000u32.to_le_bytes());
    for (i, v) in [0x800u32, 0x1000, 0x800, 0x400].iter().enumerate() {
        put(400 + i * 4, &v.to_le_bytes());
    }
    let mut text = 0x200;
    for (i, n) in needs.iter().enumerate() {
        put(0x400 + i * 20 + 12, &(0x1000 + text as u32).to_le_bytes());
        put(0x400 + text, n.as_bytes());
        text += n.len() + 1;
    }
    b
}

#[test]
fn what_a_program_asks_of_windows() {
    let of = |b: Vec<u8>| needs(&mut Cursor::new(b));
    assert_eq!(of(program(&["d3d11.dll", "XINPUT1_4.dll"])), ["d3d11.dll", "xinput1_4.dll"]);
    assert!(of(vec![0; 900]).is_empty() && of(vec![0; 3]).is_empty());
    // Broken in every place, it ends anyway.
    for i in 0..460 {
        let mut b = program(&["d3d11.dll"]);
        b[i] = 0xFF;
        of(b);
    }
    let both = |l: &[&str]| draws(&l.iter().map(|s| (*s).to_owned()).collect::<Vec<_>>());
    assert!(both(&["d3d11.dll", "xinput1_4.dll"]) && both(&["vulkan-1.dll", "dinput8.dll"]));
    assert!(!both(&["d3d11.dll", "user32.dll"]) && !both(&["xinput1_4.dll"]) && !both(&["d3dx.dll", "gameinput.dll"]));
}

#[test]
fn what_an_engine_leaves() {
    for n in ["unityplayer.dll", "fmod.dll", "fmodstudiol64.dll", "fmodex64.dll", "fmodl.dll", "oo2core_9_win64.dll", "physx3_x64.dll", "lua-win64-shipping.exe", "a.pck", "goggame-12.info"] {
        assert!(engine(n), "{n}");
    }
    for n in ["unityplayer.txt", "fmodular.dll", "oo2core_win64.dll", "-win64-shipping.exe", ".pck", "goggame-x.info", "leia.txt"] {
        assert!(!engine(n), "{n}");
    }
}

/// The file of sheets of Steam: 7 is a tool and 9 is a game.
fn sheets() -> Vec<u8> {
    let names = b"appinfo\0common\0type\0name\0";
    let one = |kind: &str| {
        let mut b = vec![0u8; 20];
        for (t, n) in [(0u8, 0u32), (0, 1), (1, 3)] {
            b.push(t);
            b.extend(n.to_le_bytes());
        }
        b.extend(b"Lua Torta\0");
        b.extend([2, 3, 0, 0, 0, 5, 0, 0, 0, 1, 2, 0, 0, 0]);
        b.extend(kind.as_bytes());
        b.extend([0, 8, 8, 8]);
        b
    };
    let (first, second) = (one("Tool"), one("Game"));
    let mut b = vec![0u8; 44];
    for (at, v) in [(0, 0x0756_442Au32), (16, 2), (20, 160), (28, names.len() as u32)] {
        b[at..at + 4].copy_from_slice(&v.to_le_bytes());
    }
    for (app, from, size) in [(7u32, 0, first.len()), (9, first.len(), second.len())] {
        let mut row = vec![0u8; 80];
        for (at, v) in [(0, app), (4, from as u32), (8, size as u32)] {
            row[at..at + 4].copy_from_slice(&v.to_le_bytes());
        }
        b.extend(row);
    }
    b.extend(names);
    b.extend(first);
    b.extend(second);
    b
}

#[test]
fn steam_says_what_it_is() {
    let all = sheets();
    let of = |b: &[u8], app| sort_in(&mut Cursor::new(b), app);
    assert_eq!((of(&all, 7).as_deref(), of(&all, 9).as_deref(), of(&all, 8)), (Some("tool"), Some("game"), None));
    for i in 0..all.len() {
        of(&all[..i], 9);
        let mut b = all.clone();
        b[i] = 0xFF;
        of(&b, 9);
    }
    let text = "\"AppState\"\n{\n\t\"appid\"\t\t\"7\"\n\t\"name\"\t\t\"Lua Torta\"\n\t\"installdir\"\t\t\"Lua\"\n}";
    assert_eq!((field(text, "appid").as_deref(), field(text, "INSTALLDIR").as_deref(), field(text, "nada")), (Some("7"), Some("Lua"), None));
}

/// With files, that are empty or made here: none of them is a program that runs.
#[cfg(windows)]
#[test]
fn by_what_is_beside_it() {
    let home = std::env::temp_dir().join(format!("boxbox-lojas-{}", std::process::id()));
    let put = |at: &str, what: &[u8]| {
        let f = home.join(at);
        std::fs::create_dir_all(f.parent().expect("a folder")).expect("a folder");
        std::fs::write(&f, what).expect("a file");
        f.to_string_lossy().into_owned()
    };
    let steam = home.join("Steam").to_string_lossy().replace('\\', "/");
    let text = |_: Hive, _: &str, name: &str| (name == "SteamPath").then(|| steam.clone());
    let notes = || Notes { text: &text, keys: &|_, _| Vec::new(), epic: [Some(home.join("velha")), Some(home.join("nova"))] };
    let is = |p: &str| kind(p, &notes());

    put(r"Discos\Lua\goggame-1.info", SHEET.as_bytes());
    assert_eq!((is(&put(r"Discos\Lua\bin\lua.exe", b"x")), is(&put(r"Discos\Lua\ajustes.exe", b"x"))), (Kind::Game, Kind::Other));

    // A folder called Games.
    let pad = put(r"Jogos\Controle Azul\controle.exe", &program(&["xinput1_4.dll", "user32.dll"]));
    let film = put(r"Games\Filmes\filme.exe", &program(&["d3d11.dll", "user32.dll"]));
    let train = put(r"Jogos\Trem\trem.exe", &program(&["d3d11.dll", "xinput1_4.dll"]));
    let sea = put(r"Games\Mar\mar.exe", b"x");
    put(r"Games\Mar\UnityPlayer.dll", b"x");
    // The first two may still be one, when they take the whole screen and draw hard.
    assert_eq!((is(&pad), is(&film), is(&train), is(&sea)), (Kind::Suspect, Kind::Suspect, Kind::Game, Kind::Game));

    let wind = put(r"XboxGames\Vento\Content\vento.exe", b"x");
    assert_eq!(is(&wind), Kind::Suspect);
    put(r"XboxGames\Vento\Content\MicrosoftGame.config", b"<Game/>");
    assert_eq!(is(&wind), Kind::Game);

    // Steam and Epic sell programs too.
    put(r"Steam\appcache\appinfo\appinfo_0.vdf", &sheets());
    for (app, folder) in [(7, "Controle"), (9, "Lua")] {
        put(&format!(r"D\steamapps\appmanifest_{app}.acf"), format!("\"AppState\"\n{{\n\"appid\" \"{app}\"\n\"installdir\" \"{folder}\"\n}}").as_bytes());
    }
    assert_eq!((is(&put(r"D\steamapps\common\Controle\a.exe", b"x")), is(&put(r"D\steamapps\common\Lua\a.exe", b"x"))), (Kind::Other, Kind::Game));
    let folder = home.join("E").to_string_lossy().replace('\\', "/");
    put(r"nova\installations.jsonl", format!("{{\"installationId\":\"a\",\"itemId\":\"i\",\"dir\":\"{folder}/Lua\"}}\n{{\"installationId\":\"b\",\"itemId\":\"j\",\"dir\":\"{folder}/Azul\"}}\n").as_bytes());
    put(r"nova\cache\prod\catalog-cache.json", br#"{"items":{"j":{"item":{"categories":[{"path":"software"}]}}}}"#);
    put(r"velha\Manifests\2.item", b"quebrado");
    assert_eq!((is(&put(r"E\Lua\a.exe", b"x")), is(&put(r"E\Azul\a.exe", b"x")), is(&put(r"E\Luazinha\a.exe", b"x"))), (Kind::Game, Kind::Other, Kind::Suspect));
    let _ = std::fs::remove_dir_all(&home);
}
