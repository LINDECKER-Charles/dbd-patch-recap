//! Mise à jour de la variante installée. Au démarrage, la coquille interroge le manifeste de son
//! canal (`latest.json` de la release GitHub) ; une version plus récente est proposée dans un
//! dialogue natif, téléchargée, vérifiée contre la clé publique embarquée, puis installée. Rien
//! n'est installé sans l'accord de l'utilisateur.

use std::error::Error;

use tauri::{AppHandle, Config};
use tauri_plugin_dialog::{DialogExt, MessageDialogButtons, MessageDialogKind};
use tauri_plugin_updater::UpdaterExt;

type BoxError = Box<dyn Error + Send + Sync>;

/// Vrai si la variante embarque un canal de mise à jour : seules celles que la CI livre en ont
/// un, jamais la variante de développement.
pub fn is_configured(config: &Config) -> bool {
    config
        .plugins
        .0
        .get("updater")
        .and_then(|updater| updater.get("endpoints"))
        .and_then(serde_json::Value::as_array)
        .is_some_and(|endpoints| !endpoints.is_empty())
}

/// Hors du fil de démarrage : un réseau absent ou un manifeste illisible ne retarde jamais la
/// fenêtre, et l'échec reste silencieux pour l'utilisateur.
pub fn spawn_check(app: AppHandle) {
    tauri::async_runtime::spawn(async move {
        if let Err(error) = check_and_offer(&app).await {
            eprintln!("mise à jour non vérifiée : {error}");
        }
    });
}

async fn check_and_offer(app: &AppHandle) -> Result<(), BoxError> {
    let Some(update) = app.updater()?.check().await? else {
        return Ok(());
    };
    let texts = Texts::for_locale(sys_locale::get_locale().as_deref());
    let dialog = app
        .dialog()
        .message(texts.body(&update.version))
        .title(texts.title)
        .kind(MessageDialogKind::Info)
        .buttons(MessageDialogButtons::OkCancelCustom(
            texts.install.to_owned(),
            texts.later.to_owned(),
        ));
    let accepted = tauri::async_runtime::spawn_blocking(move || dialog.blocking_show()).await?;
    if !accepted {
        return Ok(());
    }
    // Sous Windows, l'installeur NSIS ferme l'application lui-même ; ailleurs, on relance.
    update.download_and_install(|_, _| {}, || {}).await?;
    app.restart();
}

/// Textes du dialogue, dans la langue que la page choisirait d'elle-même : l'anglais pour un
/// système en anglais, le français sinon (`detectLanguage` du front).
#[derive(Debug, PartialEq, Eq)]
struct Texts {
    title: &'static str,
    body: &'static str,
    install: &'static str,
    later: &'static str,
}

const FRENCH: Texts = Texts {
    title: "Mise à jour disponible",
    body: "La version {version} de DBD Patch Recap est disponible. L'installer maintenant ? L'application redémarrera.",
    install: "Installer",
    later: "Plus tard",
};

const ENGLISH: Texts = Texts {
    title: "Update available",
    body: "DBD Patch Recap {version} is available. Install it now? The app will restart.",
    install: "Install",
    later: "Later",
};

impl Texts {
    fn for_locale(locale: Option<&str>) -> &'static Self {
        let is_english = locale.is_some_and(|tag| {
            tag.get(..2)
                .is_some_and(|base| base.eq_ignore_ascii_case("en"))
        });
        if is_english {
            &ENGLISH
        } else {
            &FRENCH
        }
    }

    /// Le numéro de build (`+183`) départage les livraisons pour le greffon, pas pour l'utilisateur.
    fn body(&self, version: &str) -> String {
        let release = version
            .split_once('+')
            .map_or(version, |(release, _)| release);
        self.body.replace("{version}", release)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn config(updater: Option<serde_json::Value>) -> Config {
        let mut config: Config = serde_json::from_value(serde_json::json!({
            "identifier": "com.lindecker.deadbydaylight-recap.test"
        }))
        .expect("configuration minimale valide");
        if let Some(updater) = updater {
            config.plugins.0.insert("updater".to_owned(), updater);
        }
        config
    }

    #[test]
    fn updates_need_an_endpoint() {
        assert!(!is_configured(&config(None)));
        assert!(!is_configured(&config(Some(serde_json::json!({
            "pubkey": "clé",
            "endpoints": []
        })))));
        assert!(is_configured(&config(Some(serde_json::json!({
            "pubkey": "clé",
            "endpoints": ["https://github.com/o/r/releases/latest/download/latest.json"]
        })))));
    }

    #[test]
    fn dialog_language_follows_the_front() {
        assert_eq!(Texts::for_locale(Some("en-US")), &ENGLISH);
        assert_eq!(Texts::for_locale(Some("EN")), &ENGLISH);
        assert_eq!(Texts::for_locale(Some("fr-FR")), &FRENCH);
        assert_eq!(Texts::for_locale(Some("de-DE")), &FRENCH);
        assert_eq!(Texts::for_locale(Some("e")), &FRENCH);
        assert_eq!(Texts::for_locale(None), &FRENCH);
    }

    #[test]
    fn body_names_the_offered_release_without_its_build() {
        assert!(FRENCH.body("0.2.0+41").contains("version 0.2.0 de"));
        assert!(ENGLISH.body("0.2.0+41").contains("Recap 0.2.0 is"));
        assert!(FRENCH.body("0.2.0").contains("version 0.2.0 de"));
    }
}
