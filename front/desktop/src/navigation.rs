//! Garde de navigation de la fenêtre principale. La page affiche des notes de patch et des liens
//! vers leurs sources : elle ne doit jamais quitter le front embarqué, et un lien externe s'ouvre
//! dans le navigateur du poste, où il ne voit ni la coquille ni ses greffons.

use tauri::Url;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Decision {
    /// Une page du front embarqué : la fenêtre y navigue.
    Allow,
    /// Un lien HTTPS externe : le navigateur du poste l'ouvre, la fenêtre reste où elle est.
    OpenExternally,
    /// Tout le reste (http en clair, `file:`, `javascript:`, schémas d'application) : ignoré.
    Block,
}

#[derive(Debug, Clone)]
pub struct Policy {
    dev_url: Option<Url>,
}

impl Policy {
    /// `dev_url` : origine du serveur de développement, admise sous `tauri dev` seulement.
    pub fn new(dev_url: Option<Url>) -> Self {
        Self { dev_url }
    }

    pub fn decide(&self, url: &Url) -> Decision {
        if self.is_app(url) {
            Decision::Allow
        } else if url.scheme() == "https" {
            Decision::OpenExternally
        } else {
            Decision::Block
        }
    }

    fn is_app(&self, url: &Url) -> bool {
        is_bundled_asset(url)
            || self
                .dev_url
                .as_ref()
                .is_some_and(|dev| dev.origin() == url.origin())
    }
}

/// Origine des fichiers embarqués : `https://tauri.localhost` sous Windows (`useHttpsScheme`),
/// `tauri://localhost` sous macOS et Linux.
fn is_bundled_asset(url: &Url) -> bool {
    let host = url.host_str();
    match url.scheme() {
        "https" => host == Some("tauri.localhost") && url.port().is_none(),
        "tauri" => host == Some("localhost"),
        _ => false,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn url(value: &str) -> Url {
        Url::parse(value).expect("URL de test valide")
    }

    fn released() -> Policy {
        Policy::new(None)
    }

    #[test]
    fn bundled_pages_stay_in_the_window() {
        for page in [
            "https://tauri.localhost/",
            "https://tauri.localhost/recap?debut=2026-01-01",
            "tauri://localhost/element/perk/dead-hard",
        ] {
            assert_eq!(released().decide(&url(page)), Decision::Allow, "{page}");
        }
    }

    #[test]
    fn https_links_open_in_the_system_browser() {
        for link in [
            "https://store.steampowered.com/news/app/381210",
            "https://deadbydaylight.com/news/",
            // Ni un hôte qui ne fait que commencer comme celui des fichiers embarqués, ni un autre
            // port de cet hôte, ne sont l'origine embarquée.
            "https://tauri.localhost.example.com/",
            "https://tauri.localhost:8443/",
        ] {
            assert_eq!(
                released().decide(&url(link)),
                Decision::OpenExternally,
                "{link}"
            );
        }
    }

    #[test]
    fn other_schemes_are_ignored() {
        for target in [
            "http://store.steampowered.com/",
            "http://tauri.localhost/",
            "file:///C:/Windows/System32/calc.exe",
            "javascript:alert(1)",
            "steam://run/381210",
            "tauri://example.com/",
        ] {
            assert_eq!(released().decide(&url(target)), Decision::Block, "{target}");
        }
    }

    #[test]
    fn dev_server_is_trusted_only_when_given() {
        let dev = Policy::new(Some(url("http://localhost:4200")));
        assert_eq!(
            dev.decide(&url("http://localhost:4200/recap")),
            Decision::Allow
        );
        assert_eq!(dev.decide(&url("http://localhost:4310/")), Decision::Block);
        assert_eq!(
            released().decide(&url("http://localhost:4200/recap")),
            Decision::Block
        );
    }
}
