// Sans console en release : l'application s'ouvre seule, sans fenêtre de terminal derrière elle.
#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

fn main() {
    dbd_recap_desktop_lib::run();
}
