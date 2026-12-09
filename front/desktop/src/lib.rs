//! Coquille de bureau de DBD Patch Recap : une fenêtre qui sert le front Angular embarqué, les
//! liens externes ouverts dans le navigateur du poste, et la mise à jour signée de la variante
//! installée. La page ne reçoit aucune permission IPC : tout ce qui touche au système passe par
//! ce code.

mod navigation;
mod updates;

use std::error::Error;

use navigation::{Decision, Policy};
use tauri::webview::NewWindowResponse;
use tauri::{AppHandle, Manager, Url, WebviewWindowBuilder};
use tauri_plugin_opener::OpenerExt;

const MAIN_WINDOW: &str = "main";

pub fn run() {
    let context = tauri::generate_context!();
    let updates_enabled = updates::is_configured(context.config());

    // Enregistrée la première : une seconde instance s'arrête avant d'initialiser le reste.
    let mut builder = tauri::Builder::default()
        .plugin(tauri_plugin_single_instance::init(|app, _args, _cwd| {
            focus_main_window(app)
        }))
        .plugin(tauri_plugin_dialog::init())
        .plugin(tauri_plugin_opener::init());
    // Le greffon refuse de démarrer sans sa section de configuration, que seules les variantes
    // livrées par la CI portent.
    if updates_enabled {
        builder = builder.plugin(tauri_plugin_updater::Builder::new().build());
    }

    builder
        .setup(move |app| {
            open_main_window(app.handle())?;
            if updates_enabled {
                updates::spawn_check(app.handle().clone());
            }
            Ok(())
        })
        .run(context)
        .expect("la coquille de bureau n'a pas pu démarrer");
}

/// Fenêtre décrite par `tauri.conf.json` (`create: false`), créée ici pour lui poser la garde de
/// navigation avant le premier chargement.
fn open_main_window(app: &AppHandle) -> Result<(), Box<dyn Error>> {
    let config = app
        .config()
        .app
        .windows
        .iter()
        .find(|window| window.label == MAIN_WINDOW)
        .ok_or("fenêtre principale absente de tauri.conf.json")?
        .clone();
    // L'origine du serveur de développement n'est de confiance que sous `tauri dev`.
    let dev_url = if tauri::is_dev() {
        app.config().build.dev_url.clone()
    } else {
        None
    };
    let policy = Policy::new(dev_url);
    let navigation_policy = policy.clone();
    let navigation_app = app.clone();
    let popup_app = app.clone();

    WebviewWindowBuilder::from_config(app, &config)?
        .title(app.package_info().name.clone())
        .on_navigation(move |url| match navigation_policy.decide(url) {
            Decision::Allow => true,
            Decision::OpenExternally => {
                open_externally(&navigation_app, url);
                false
            }
            Decision::Block => false,
        })
        // `target="_blank"` : jamais de seconde fenêtre, le navigateur du poste s'en charge.
        .on_new_window(move |url, _features| {
            if policy.decide(&url) == Decision::OpenExternally {
                open_externally(&popup_app, &url);
            }
            NewWindowResponse::Deny
        })
        .build()?;
    Ok(())
}

fn open_externally(app: &AppHandle, url: &Url) {
    if let Err(error) = app.opener().open_url(url.as_str(), None::<&str>) {
        eprintln!("lien externe non ouvert ({url}) : {error}");
    }
}

fn focus_main_window(app: &AppHandle) {
    if let Some(window) = app.get_webview_window(MAIN_WINDOW) {
        // Au mieux : une fenêtre qui refuse le premier plan reste ouverte telle quelle.
        let _ = window.unminimize();
        let _ = window.show();
        let _ = window.set_focus();
    }
}
