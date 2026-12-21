using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARLaserTag.Core
{
    public enum AppLanguage
    {
        English = 0,
        French = 1,
        German = 2,
        Italian = 3,
        Spanish = 4,
        Portuguese = 5
    }

    /// <summary>
    /// Complete 6-language localization system (EN, FR, DE, IT, ES, PT) with:
    /// - Automatic first-launch pre-selection from device SystemLanguage.
    /// - Persistent storage in PlayerPrefs ("ARFPS_LanguageCode").
    /// - Live runtime UI switching via OnLanguageChanged.
    /// </summary>
    public static class LocalizationManager
    {
        private const string PrefsKey = "ARFPS_LanguageCode";

        public static AppLanguage CurrentLanguage { get; private set; } = AppLanguage.French;
        public static bool HasUserChosenLanguage => PlayerPrefs.HasKey(PrefsKey);

        public static event Action<AppLanguage> OnLanguageChanged;

        private static bool _initialized;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            if (PlayerPrefs.HasKey(PrefsKey))
            {
                string saved = PlayerPrefs.GetString(PrefsKey, "FR");
                CurrentLanguage = CodeToLanguage(saved);
            }
            else
            {
                CurrentLanguage = DetectDeviceLanguage();
            }
        }

        public static AppLanguage DetectDeviceLanguage()
        {
            return Application.systemLanguage switch
            {
                SystemLanguage.French => AppLanguage.French,
                SystemLanguage.German => AppLanguage.German,
                SystemLanguage.Italian => AppLanguage.Italian,
                SystemLanguage.Spanish => AppLanguage.Spanish,
                SystemLanguage.Portuguese => AppLanguage.Portuguese,
                _ => AppLanguage.English
            };
        }

        public static void SetLanguage(AppLanguage lang, bool persist = true)
        {
            Initialize();
            CurrentLanguage = lang;
            if (persist)
            {
                PlayerPrefs.SetString(PrefsKey, LanguageToCode(lang));
                PlayerPrefs.Save();
            }
            OnLanguageChanged?.Invoke(lang);
        }

        public static string LanguageToCode(AppLanguage lang) => lang switch
        {
            AppLanguage.English => "EN",
            AppLanguage.French => "FR",
            AppLanguage.German => "DE",
            AppLanguage.Italian => "IT",
            AppLanguage.Spanish => "ES",
            AppLanguage.Portuguese => "PT",
            _ => "EN"
        };

        public static AppLanguage CodeToLanguage(string code) => (code ?? "").ToUpperInvariant() switch
        {
            "FR" => AppLanguage.French,
            "DE" => AppLanguage.German,
            "IT" => AppLanguage.Italian,
            "ES" => AppLanguage.Spanish,
            "PT" => AppLanguage.Portuguese,
            _ => AppLanguage.English
        };

        public static string Get(string key)
        {
            Initialize();
            if (string.IsNullOrEmpty(key)) return "";
            if (Table.TryGetValue(key, out string[] vals))
            {
                int idx = (int)CurrentLanguage;
                if (idx >= 0 && idx < vals.Length && !string.IsNullOrEmpty(vals[idx]))
                    return vals[idx];
                return vals[0];
            }
            return key;
        }

        public static string Format(string key, params object[] args)
        {
            string fmt = Get(key);
            try { return string.Format(fmt, args); }
            catch { return fmt; }
        }

        // Order in each array: [0]=EN, [1]=FR, [2]=DE, [3]=IT, [4]=ES, [5]=PT
        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            // Splash & Language Selection
            ["splash_skip"] = new[] { "Tap to skip", "Toucher pour passer", "Tippen zum Überspringen", "Tocca per saltare", "Toca para omitir", "Toque para pular" },
            ["lang_header"] = new[] { "CHOOSE LANGUAGE", "CHOISIR LA LANGUE", "SPRACHE WÄHLEN", "SCEGLI LA LINGUA", "ELEGIR IDIOMA", "ESCOLHER IDIOMA" },
            ["lang_confirm"] = new[] { "CONTINUE", "CONTINUER", "WEITER", "CONTINUA", "CONTINUAR", "CONTINUAR" },

            // Safety Disclaimer
            ["safety_header"] = new[] { "SAFETY & PLAY AREA", "SÉCURITÉ & ZONE DE JEU", "SICHERHEIT & SPIELBEREICH", "SICUREZZA E AREA DI GIOCO", "SEGURIDAD Y ZONA DE JUEGO", "SEGURANÇA E ÁREA DE JOGO" },
            ["safety_body"] = new[]
            {
                "• Play only in a private, clear and authorized area.\n• Never play near roads, stairs or dangerous obstacles.\n• Stay aware of your surroundings and use MENU to pause anytime.",
                "• Jouez uniquement dans un espace privé, dégagé et autorisé.\n• Ne jouez jamais près d'une route, d'escaliers ou d'obstacles.\n• Restez attentif autour de vous et mettez en pause à tout moment.",
                "• Spiele nur in einem privaten, freien und erlaubten Bereich.\n• Spiele niemals in der Nähe von Straßen, Treppen oder Hindernissen.\n• Achte stets auf deine Umgebung und pausiere jederzeit über das Menü.",
                "• Gioca solo in uno spazio privato, libero e autorizzato.\n• Non giocare mai vicino a strade, scale o ostacoli pericolosi.\n• Presta sempre attenzione all'ambiente e metti in pausa dal menu.",
                "• Juega solo en un espacio privado, despejado y autorizado.\n• Nunca juegues cerca de carreteras, escaleras u obstáculos.\n• Mantente atento a tu entorno y pausa el juego en cualquier momento.",
                "• Jogue apenas em um espaço privado, livre e autorizado.\n• Nunca jogue perto de ruas, escadas ou obstáculos perigosos.\n• Fique atento ao seu redor e pause o jogo a qualquer momento."
            },
            ["safety_accept"] = new[] { "I understand", "J'ai compris", "Verstanden", "Ho capito", "Entendido", "Entendi" },

            // Main Menu
            ["main_header"] = new[] { "CHOOSE A MODE", "CHOISIR UN MODE", "MODUS WÄHLEN", "SCEGLI UNA MODALITÀ", "ELEGIR MODO", "ESCOLHER MODO" },
            ["mode_solo"] = new[] { "SOLO", "SOLO", "SOLO", "SOLO", "SOLO", "SOLO" },
            ["mode_solo_sub"] = new[] { "Hunt flying ducks\nand beat the high score!", "Tirez sur les canards\net faites le meilleur score !", "Jage fliegende Enten\nund knacke den Highscore!", "Spara alle anatre\ne batti il record!", "Caza patos volando\ny bate el récord!", "Cace patos voando\ne bata o recorde!" },
            ["mode_multi"] = new[] { "MULTIPLAYER", "MULTIJOUEUR", "MEHRSPIELER", "MULTIGIOCATORE", "MULTIJUGADOR", "MULTIJOGADOR" },
            ["mode_multi_sub"] = new[] { "Battle other players\nin real-time AR!", "Affrontez d'autres joueurs\nen temps réel en AR !", "Kämpfe gegen andere Spieler\nin Echtzeit-AR!", "Sfida altri giocatori\nin AR in tempo reale!", "Enfréntate a otros jugadores\nen AR en tiempo real!", "Enfrente outros jogadores\nem AR em tempo real!" },
            ["btn_play_solo"] = new[] { "PLAY SOLO", "JOUER EN SOLO", "SOLO SPIELEN", "GIOCA SOLO", "JUGAR SOLO", "JOGAR SOLO" },
            ["btn_play_multi"] = new[] { "MULTIPLAYER LOBBY", "LOBBY MULTIJOUEUR", "MEHRSPIELER-LOBBY", "LOBBY MULTIGIOCATORE", "SALA MULTIJUGADOR", "SALA MULTIJOGADOR" },
            ["btn_quit"] = new[] { "QUIT", "QUITTER", "BEENDEN", "ESCI", "SALIR", "SAIR" },
            ["tip_solo"] = new[] { "Solo Mode: Aim, shoot and score points!", "Mode Solo : Visez, tirez, marquez des points !", "Solo-Modus: Zielen, schießen und punkten!", "Modalità Solo: Mira, spara e fai punti!", "Modo Solo: ¡Apunta, dispara y suma puntos!", "Modo Solo: Mire, atire e marque pontos!" },
            ["tip_solo_rec"] = new[] { "Solo Mode: Aim, shoot and score! (Best: {0} pts)", "Mode Solo : Visez, tirez, marquez des points ! (Record : {0} pts)", "Solo-Modus: Zielen, schießen! (Rekord: {0} Pkt.)", "Modalità Solo: Mira e spara! (Record: {0} pt)", "Modo Solo: ¡Apunta y dispara! (Récord: {0} pts)", "Modo Solo: Mire e atire! (Recorde: {0} pts)" },
            ["tip_multi"] = new[] { "Multiplayer Mode: Challenge your friends in AR!", "Mode Multijoueur : Défiez vos amis en AR !", "Mehrspieler: Fordere deine Freunde in AR heraus!", "Multigiocatore: Sfida i tuoi amici in AR!", "Multijugador: ¡Desafía a tus amigos en AR!", "Multijogador: Desafie seus amigos em AR!" },

            // Solo Menus (Level FIRST -> 180° / 360° SECOND)
            ["solo_header"] = new[] { "SOLO MODE", "MODE SOLO", "SOLO-MODUS", "MODALITÀ SOLO", "MODO SOLO", "MODO SOLO" },
            ["env_lake"] = new[] { "LAKE", "ÉTANG", "SEE", "LAGO", "LAGO", "LAGO" },
            ["env_lake_sub"] = new[] { "Shimmering pond, reeds\nand sunlit wooden dock", "Étang réaliste, roseaux\net ponton au soleil", "Glitzernder See, Schilf\nund Holzsteg im Licht", "Stagno realistico, canne\ne pontile al sole", "Estanque realista, juncos\ny muelle de madera", "Lago realista, juncos\ne píer de madeira" },
            ["env_fields"] = new[] { "FIELDS", "CHAMPS", "FELDER", "CAMPI", "CAMPOS", "CAMPOS" },
            ["env_fields_sub"] = new[] { "Golden wheat, red barn\nand rustic country lane", "Blé doré, ferme rouge\net chemin de campagne", "Goldener Weizen, rote\nScheune und Feldweg", "Grano dorato, fattoria\nrossa e sentiero", "Trigo dorado, granero\nrojo y camino rural", "Trigo dourado, celeiro\nvermelho e estrada rural" },
            ["env_forest"] = new[] { "FOREST", "FORÊT", "WALD", "FORESTA", "BOSQUE", "FLORESTA" },
            ["env_forest_sub"] = new[] { "Alpine pines, ferns\nand sunlit forest clearing", "Sapins alpins, fougères\net clairière ensoleillée", "Tannen, Farne und\nsonnige Waldlichtung", "Abeti alpini, felci\ne radura soleggiata", "Pinos alpinos, helechos\ny claro soleado", "Pinheiros alpinos, samambaias\ne clareira ensolarada" },
            ["env_city"] = new[] { "INFECTED CITY", "VILLE INFECTÉE", "INFIZIERTE STADT", "CITTÀ INFETTA", "CIUDAD INFECTADA", "CIDADE INFECTADA" },
            ["env_range"] = new[] { "SHOOTING RANGE", "STAND DE TIR", "SCHIESSSTAND", "POLIGONO", "GALERÍA DE TIRO", "ESTANDE DE TIRO" },
            ["tip_choose_env"] = new[] { "Choose your 3D hunting ground — then pick 180° or 360°!", "Choisissez votre décor 3D — puis choisissez le mode 180° ou 360° !", "Wähle dein 3D-Revier — dann 180° oder 360°!", "Scegli il tuo scenario 3D — poi seleziona 180° o 360°!", "¡Elige tu escenario 3D y luego el modo 180° o 360°!", "Escolha o cenário 3D — depois selecione 180° ou 360°!" },
            ["mode_180"] = new[] { "180° MODE", "MODE 180°", "180°-MODUS", "MODALITÀ 180°", "MODO 180°", "MODO 180°" },
            ["mode_180_sub"] = new[] { "Ducks fly in front of you!\nIdeal when seated", "Les canards restent devant vous !\nIdéal pour jouer assis", "Enten fliegen vor dir!\nIdeal im Sitzen", "Le anatre volano davanti a te!\nIdeale da seduti", "¡Los patos vuelan frente a ti!\nIdeal para jugar sentado", "Os patos voam à sua frente!\nIdeal para jogar sentado" },
            ["mode_360"] = new[] { "360° MODE", "MODE 360°", "360°-MODUS", "MODALITÀ 360°", "MODO 360°", "MODO 360°" },
            ["mode_360_sub"] = new[] { "Ducks fly all around 360°\nin your 3D world!", "Les canards volent à 360°\ntout autour de vous en 3D !", "Enten fliegen 360° rund\num dich in der 3D-Welt!", "Le anatre volano a 360°\ntutto intorno a te in 3D!", "¡Los patos vuelan 360°\na tu alrededor en 3D!", "Os patos voam 360°\nao seu redor em 3D!" },
            ["tip_angle"] = new[] { "Tilt your phone or drag your finger on screen to aim!", "Inclinez le téléphone ou glissez votre doigt sur l'écran pour viser !", "Neige das Handy oder wische über den Bildschirm zum Zielen!", "Inclina il telefono o scorri il dito sullo schermo per mirare!", "¡Inclina el teléfono o desliza el dedo para apuntar!", "Incline o celular ou arraste o dedo na tela para mirar!" },
            ["record_badge"] = new[] { "BEST: {0} PTS", "RECORD : {0} PTS", "REKORD: {0} PKT", "RECORD: {0} PT", "RÉCORD: {0} PTS", "RECORDE: {0} PTS" },

            // Multiplayer Lobby
            ["lobby_header"] = new[] { "AR MULTIPLAYER", "MULTIJOUEUR AR", "AR-MEHRSPIELER", "MULTIGIOCATORE AR", "MULTIJUGADOR AR", "MULTIJOGADOR AR" },
            ["lobby_name_lbl"] = new[] { "YOUR NICKNAME", "VOTRE PSEUDO", "DEIN SPIELERNAME", "IL TUO NOME", "TU APODO", "SEU APELIDO" },
            ["lobby_name_ph"] = new[] { "Enter nickname...", "Votre pseudo...", "Name eingeben...", "Inserisci nome...", "Tu apodo...", "Seu apelido..." },
            ["lobby_host_btn"] = new[] { "CREATE MATCH\n(HOST)", "CRÉER UNE PARTIE\n(HÔTE)", "SPIEL ERSTELLEN\n(HOST)", "CREA PARTITA\n(HOST)", "CREAR PARTIDA\n(ANFITRIÓN)", "CRIAR PARTIDA\n(HOST)" },
            ["lobby_code_lbl"] = new[] { "SESSION CODE OR HOST IP", "CODE SESSION OU IP HÔTE", "SITZUNGSCODE ODER HOST-IP", "CODICE SESSIONE O IP HOST", "CÓDIGO DE SESIÓN O IP", "CÓDIGO DA SESSÃO OU IP" },
            ["lobby_code_ph"] = new[] { "Code (e.g. K7M2)...", "Code (ex: K7M2)...", "Code (z.B. K7M2)...", "Codice (es. K7M2)...", "Código (ej. K7M2)...", "Código (ex. K7M2)..." },
            ["lobby_join_btn"] = new[] { "JOIN", "REJOINDRE", "BEITRETEN", "UNISCITI", "UNIRSE", "ENTRAR" },
            ["lobby_wifi_hdr"] = new[] { "MATCHES FOUND ON WI-FI", "PARTIES DÉTECTÉES SUR LE WI-FI", "SPIELE IM WLAN GEFUNDEN", "PARTITE TROVATE SU WI-FI", "PARTIDAS EN WI-FI", "PARTIDAS NO WI-FI" },
            ["lobby_searching"] = new[] { "Searching local Wi-Fi...", "Recherche sur le réseau Wi-Fi...", "Suche im lokalen WLAN...", "Ricerca nella rete Wi-Fi...", "Buscando en Wi-Fi local...", "Procurando no Wi-Fi local..." },
            ["lobby_status_default"] = new[] { "Connect smartphones to the same Wi-Fi (or hotspot).", "Connectez les smartphones au même Wi-Fi (ou partage de connexion).", "Verbinde Smartphones mit demselben WLAN (oder Hotspot).", "Collega gli smartphone allo stesso Wi-Fi (o hotspot).", "Conecta los teléfonos al mismo Wi-Fi (o zona Wi-Fi).", "Conecte os celulares ao mesmo Wi-Fi (ou roteador)." },
            ["lobby_no_lan"] = new[] { "No match detected on Wi-Fi.\n(Create one on another phone or enter its IP.)", "Aucune partie détectée sur le Wi-Fi.\n(Créez-en une sur un autre téléphone ou saisissez son IP.)", "Kein Spiel im WLAN gefunden.\n(Erstelle eines oder gib die IP ein.)", "Nessuna partita su Wi-Fi.\n(Creane una o inserisci l'IP.)", "No hay partidas en Wi-Fi.\n(Crea una o introduce su IP.)", "Nenhuma partida no Wi-Fi.\n(Crie uma ou digite o IP.)" },
            ["lobby_quick_join"] = new[] { "JOIN {0} ({1})", "REJOINDRE {0} ({1})", "BEITRETEN {0} ({1})", "UNISCITI {0} ({1})", "UNIRSE {0} ({1})", "ENTRAR {0} ({1})" },

            // In-Game Menu / Pause & Settings
            ["menu_header"] = new[] { "MENU", "MENU", "MENÜ", "MENU", "MENÚ", "MENU" },
            ["btn_resume"] = new[] { "RESUME", "REPRENDRE", "FORTSETZEN", "RIPRENDI", "REANUDAR", "RETOMAR" },
            ["btn_calibrate"] = new[] { "CALIBRATE AR", "CALIBRER AR", "AR KALIBRIEREN", "CALIBRA AR", "CALIBRAR AR", "CALIBRAR AR" },
            ["btn_reset_ar"] = new[] { "RESET AR", "RÉINITIALISER AR", "AR ZURÜCKSETZEN", "RIPRISTINA AR", "REINICIAR AR", "REINICIAR AR" },
            ["btn_reset_ar_short"] = new[] { "RESET AR", "RESET AR", "RESET AR", "RESET AR", "RESET AR", "RESET AR" },
            ["btn_menu_short"] = new[] { "MENU", "MENU", "MENÜ", "MENU", "MENÚ", "MENU" },
            ["btn_settings"] = new[] { "SETTINGS", "RÉGLAGES", "EINSTELLUNGEN", "IMPOSTAZIONI", "AJUSTES", "CONFIGURAÇÕES" },
            ["btn_main_menu"] = new[] { "MAIN MENU", "MENU PRINCIPAL", "HAUPTMENÜ", "MENU PRINCIPALE", "MENÚ PRINCIPAL", "MENU PRINCIPAL" },
            ["btn_replay"] = new[] { "PLAY AGAIN", "REJOUER", "NOCHMAL", "RIGIOCA", "JUGAR DE NUEVO", "JOGAR NOVAMENTE" },
            ["btn_new_round"] = new[] { "NEW ROUND", "NOUVELLE MANCHE", "NEUE RUNDE", "NUOVO ROUND", "NUEVA RONDA", "NOVA RODADA" },
            ["btn_close"] = new[] { "CLOSE", "FERMER", "SCHLIESSEN", "CHIUDI", "CERRAR", "FECHAR" },
            ["btn_defaults"] = new[] { "DEFAULTS", "PAR DÉFAUT", "STANDARD", "PREDEFINITI", "POR DEFECTO", "PADRÃO" },

            // Settings labels
            ["set_master"] = new[] { "MASTER VOLUME", "VOLUME GÉNÉRAL", "GESAMTLAUTSTÄRKE", "VOLUME GENERALE", "VOLUMEN GENERAL", "VOLUME GERAL" },
            ["set_ambient"] = new[] { "AMBIENCE & MUSIC", "AMBIANCE & MUSIQUE", "AMBIENTE & MUSIK", "AMBIENTE E MUSICA", "AMBIENTE Y MÚSICA", "AMBIENTE E MÚSICA" },
            ["set_gyro"] = new[] { "GYRO SENSITIVITY", "SENSIBILITÉ GYROSCOPE", "GYRO-EMPFINDLICHKEIT", "SENSIBILITÀ GIROSCOPIO", "SENSIBILIDAD GIROSCOPIO", "SENSIBILIDADE GIROSCÓPIO" },
            ["set_touch"] = new[] { "TOUCH SENSITIVITY", "SENSIBILITÉ TACTILE", "TOUCH-EMPFINDLICHKEIT", "SENSIBILITÀ TOUCH", "SENSIBILIDAD TÁCTIL", "SENSIBILIDADE TOQUE" },
            ["set_haptics_on"] = new[] { "VIBRATION: ON", "VIBRATIONS : ACTIVÉES", "VIBRATION: AN", "VIBRAZIONE: ATTIVA", "VIBRACIÓN: ACTIVADA", "VIBRAÇÃO: ATIVADA" },
            ["set_haptics_off"] = new[] { "VIBRATION: OFF", "VIBRATIONS : DÉSACTIVÉES", "VIBRATION: AUS", "VIBRAZIONE: DISATTIVA", "VIBRACIÓN: DESACTIVADA", "VIBRAÇÃO: DESATIVADA" },

            // Gameplay HUD & Match End
            ["btn_fire"] = new[] { "FIRE", "FIRE", "FEUER", "FUOCO", "FUEGO", "ATIRAR" },
            ["btn_reload"] = new[] { "RELOAD", "RELOAD", "LADEN", "RICARICA", "RECARGAR", "RECARREGAR" },
            ["hud_reloading"] = new[] { "RELOADING...", "RECHARGEMENT...", "NACHLADEN...", "RICARICA...", "RECARGANDO...", "RECARREGANDO..." },
            ["hud_empty"] = new[] { "EMPTY", "VIDE", "LEER", "VUOTO", "VACÍO", "VAZIO" },
            ["hud_score_line"] = new[] { "SCORE: {0}{1}\nBEST: {2}  •  DUCKS: {3}", "SCORE : {0}{1}\nRECORD : {2}  •  CANARDS : {3}", "PUNKTE: {0}{1}\nREKORD: {2}  •  ENTEN: {3}", "PUNTI: {0}{1}\nRECORD: {2}  •  ANATRE: {3}", "PUNTOS: {0}{1}\nRÉCORD: {2}  •  PATOS: {3}", "PONTOS: {0}{1}\nRECORDE: {2}  •  PATOS: {3}" },
            ["toast_start_180"] = new[] { "180° MODE! Tilt your phone or drag to aim!", "MODE 180° ! Inclinez le téléphone ou glissez le doigt pour viser !", "180°-MODUS! Neige das Handy oder wische zum Zielen!", "MODALITÀ 180°! Inclina il telefono o scorri per mirare!", "¡MODO 180°! ¡Inclina el teléfono o desliza para apuntar!", "MODO 180°! Incline o celular ou arraste para mirar!" },
            ["toast_start_360"] = new[] { "360° MODE! Look all around 360° to hunt ducks!", "MODE 360° ! Regardez tout autour à 360° pour chasser les canards !", "360°-MODUS! Schau dich rundum 360° um!", "MODALITÀ 360°! Guardati intorno a 360°!", "¡MODO 360°! ¡Mira alrededor en 360° para cazar patos!", "MODO 360°! Olhe ao redor em 360° para caçar!" },
            ["hint_behind"] = new[] { "DUCK BEHIND YOU!", "CANARD DERRIÈRE VOUS !", "ENTE HINTER DIR!", "ANATRA DIETRO DI TE!", "¡PATO DETRÁS DE TI!", "PATO ATRÁS DE VOCÊ!" },
            ["hint_left"] = new[] { "<< DUCK ON THE LEFT", "<< CANARD À GAUCHE", "<< ENTE LINKS", "<< ANATRA A SINISTRA", "<< PATO A LA IZQUIERDA", "<< PATO À ESQUERDA" },
            ["hint_right"] = new[] { "DUCK ON THE RIGHT >>", "CANARD À DROITE >>", "ENTE RECHTS >>", "ANATRA A DESTRA >>", "PATO A LA DERECHA >>", "PATO À DIREITA >>" },
            ["wave_2"] = new[] { "WAVE 2: FASTER DUCKS!", "VAGUE 2 : CANARDS PLUS RAPIDES !", "WELLE 2: SCHNELLERE ENTEN!", "ONDATA 2: ANATRE PIÙ VELOCI!", "¡OLEADA 2: PATOS MÁS RÁPIDOS!", "ONDA 2: PATOS MAIS RÁPIDOS!" },
            ["wave_3"] = new[] { "WAVE 3: DOUBLE FLOCK!", "VAGUE 3 : VOLÉE INTENSE !", "WELLE 3: DOPPELSCHWARM!", "ONDATA 3: STORMO INTENSO!", "¡OLEADA 3: BANDADA INTENSA!", "ONDA 3: BANDO INTENSO!" },
            ["wave_4"] = new[] { "WAVE 4: FINAL FRENZY!", "VAGUE 4 : FRÉNÉSIE FINALE !", "WELLE 4: FINALES FIEBER!", "ONDATA 4: FRENESIA FINALE!", "¡OLEADA 4: FRENESÍ FINAL!", "ONDA 4: FRENESI FINAL!" },

            // Solo Game Selector (Duck Hunt / Ball-Trap / Tower Defense)
            ["solo_duck"] = new[] { "DUCK HUNT", "DUCK HUNT", "ENTENJAGD", "DUCK HUNT", "DUCK HUNT", "DUCK HUNT" },
            ["solo_duck_sub"] = new[] { "180° / 360° Mode\nHunt flying ducks!", "Mode 180° / 360°\nChassez les canards !", "180° / 360°-Modus\nJage fliegende Enten!", "Modalità 180° / 360°\nCaccia le anatre!", "Modo 180° / 360°\n¡Caza patos volando!", "Modo 180° / 360°\nCace patos voando!" },
            ["solo_balltrap"] = new[] { "BALL-TRAP  180°", "BALL-TRAP  180°", "TONTAUBEN  180°", "PIATTELLO  180°", "PLATO  180°", "PRATO  180°" },
            ["solo_balltrap_sub"] = new[] { "180° Mode • Smash fast\nclay targets!", "Mode 180° • Éclatez\nles plateaux au fusil !", "180°-Modus • Schnelle\nTontauben im Flug!", "Modalità 180° • Colpisci\ni piattelli in volo!", "Modo 180° • ¡Destroza\nplatos con escopeta!", "Modo 180° • Acerte\npratos com espingarda!" },
            ["solo_zombie"] = new[] { "ZOMBIES  360°", "ZOMBIES  360°", "ZOMBIES  360°", "ZOMBIE  360°", "ZOMBIS  360°", "ZUMBIS  360°" },
            ["solo_zombie_sub"] = new[] { "Infected city 360° •\nFree room-scale move!", "Ville infectée 360° •\nDéplacement libre !", "Infizierte Stadt 360° •\nFreie Bewegung!", "Città infetta 360° •\nMovimento libero!", "Ciudad infectada 360° •\n¡Movimiento libre!", "Cidade infectada 360° •\nMovimento livre!" },
            ["solo_range"] = new[] { "SHOOTING RANGE", "STAND DE TIR", "SCHIESSSTAND", "POLIGONO", "GALERÍA DE TIRO", "ESTANDE DE TIRO" },
            ["solo_range_sub"] = new[] { "Test every weapon at\n5m, 10m, 25m & 50m", "Testez chaque arme\nà 5m, 10m, 25m et 50m", "Teste jede Waffe auf\n5m, 10m, 25m & 50m", "Prova ogni arma a\n5m, 10m, 25m e 50m", "Prueba cada arma a\n5m, 10m, 25m y 50m", "Teste cada arma a\n5m, 10m, 25m e 50m" },

            // Shooting Range HUD
            ["range_hud_line"] = new[] { "TARGET {0}M • SHOTS: {1}\nACCURACY: {2}% • SCORE: {3}", "CIBLE {0}M • TIRS : {1}\nPRÉCISION : {2}% • SCORE : {3}", "ZIEL {0}M • SCHÜSSE: {1}\nTREFFER: {2}% • PKT: {3}", "BERSAGLIO {0}M • COLPI: {1}\nPRECISIONE: {2}% • PT: {3}", "BLANCO {0}M • TIROS: {1}\nPRECISIÓN: {2}% • PTS: {3}", "ALVO {0}M • TIROS: {1}\nPRECISÃO: {2}% • PTS: {3}" },
            ["range_ready"] = new[] { "READY — AIM & FIRE!", "PRÊT — VISEZ ET TIREZ !", "BEREIT — ZIELEN & FEUERN!", "PRONTO — MIRA E SPARA!", "¡LISTO — APUNTA Y DISPARA!", "PRONTO — MIRE E ATIRE!" },
            ["range_bullseye"] = new[] { "BULLSEYE 10 PTS • {0:F1} cm", "CENTRE 10 PTS • Écart : {0:F1} cm", "VOLTREFFER 10 PKT • {0:F1} cm", "CENTRO 10 PT • {0:F1} cm", "¡CENTRO 10 PTS • {0:F1} cm!", "NA MOSCA 10 PTS • {0:F1} cm" },
            ["range_hit"] = new[] { "ZONE {0} PTS • {1:F1} cm", "ZONE {0} PTS • Écart : {1:F1} cm", "ZONE {0} PKT • {1:F1} cm", "ZONA {0} PT • {1:F1} cm", "ZONA {0} PTS • {1:F1} cm", "ZONA {0} PTS • {1:F1} cm" },
            ["range_miss"] = new[] { "MISS — OFF TARGET", "HORS CIBLE", "DANEBEN — KEIN TREFFER", "FUORI BERSAGLIO", "FUERA DE BLANCO", "FORA DO ALVO" },
            ["range_weapon_btn"] = new[] { "WEAPON: {0}", "ARME : {0}", "WAFFE: {0}", "ARMA: {0}", "ARMA: {0}", "ARMA: {0}" },
            ["range_reset_btn"] = new[] { "RESET", "RESET", "RESET", "RESET", "RESET", "RESET" },
            ["range_close"] = new[] { "CLOSE", "PRÈS", "NAH", "VICINO", "CERCA", "PERTO" },
            ["fire_mode_auto"] = new[] { "AUTO", "AUTO", "AUTO", "AUTO", "AUTO", "AUTO" },
            ["fire_mode_semi"] = new[] { "SEMI", "SEMI", "SEMI", "SEMI", "SEMI", "SEMI" },
            ["range_start_toast"] = new[]
            {
                "Tap any weapon on the counter to equip • Reel target close with CLOSE!",
                "Touchez une arme sur le comptoir pour l'équiper • Ramenez la cible avec PRÈS !",
                "Tippe auf eine Waffe auf der Theke • Hole das Ziel mit NAH heran!",
                "Tocca un'arma sul bancone per equipaggiarla • Avvicina il bersaglio con VICINO!",
                "Toca un arma en el mostrador para equiparla • Acerca el blanco con CERCA!",
                "Toque em uma arma no balcão para equipar • Puxe o alvo com PERTO!"
            },

            // Multi Game Selector (Laser Tag AR vs Duck Hunt Multi 3D)
            ["multi_select_hdr"] = new[] { "MULTIPLAYER MODE", "MODE MULTIJOUEUR", "MEHRSPIELER-MODUS", "MODALITÀ MULTI", "MODO MULTIJUGADOR", "MODO MULTIJOGADOR" },
            ["multi_lasertag"] = new[] { "LASER TAG AR", "LASER TAG AR", "LASER TAG AR", "LASER TAG AR", "LASER TAG AR", "LASER TAG AR" },
            ["multi_lasertag_sub"] = new[] { "Real-room AR battle\nwith rear camera!", "Combat réel en AR\navec la caméra !", "Echtzeit-AR-Kampf\nmit Rückkamera!", "Battaglia AR reale\ncon fotocamera!", "¡Batalla AR real\ncon la cámara!", "Batalha AR real\ncom a câmera!" },
            ["multi_duck"] = new[] { "DUCK HUNT 3D", "DUCK HUNT 3D", "DUCK HUNT 3D", "DUCK HUNT 3D", "DUCK HUNT 3D", "DUCK HUNT 3D" },
            ["multi_duck_sub"] = new[] { "Race for the same ducks\nwith a 3D hunter rival!", "Mêmes canards en live\navec chasseur 3D !", "Gleiche Enten live\nmit 3D-Jäger-Rivale!", "Stesse anatre live\ncon cacciatore 3D!", "¡Mismos patos en vivo\ncon cazador 3D!", "Mesmos patos ao vivo\ncom caçador 3D!" },

            // Ball-Trap HUD & Summary
            ["bt_hud_line"] = new[] { "CLAYS: {0}{1}\nBEST: {2}  •  HITS: {3}", "SCORE : {0}{1}\nRECORD : {2}  •  PLATEAUX : {3}", "PUNKTE: {0}{1}\nREKORD: {2}  •  TREFFER: {3}", "PUNTI: {0}{1}\nRECORD: {2}  •  PIATTELLI: {3}", "PUNTOS: {0}{1}\nRÉCORD: {2}  •  PLATOS: {3}", "PONTOS: {0}{1}\nRECORDE: {2}  •  PRATOS: {3}" },
            ["bt_pull"] = new[] { "PULL! Watch the launchers!", "PULL ! Surveillez les lanceurs !", "PULL! Achte auf die Werfer!", "PULL! Occhio ai lanciatori!", "¡PULL! ¡Atento a los lanzadores!", "PULL! Fique de olho nos lançadores!" },
            ["bt_double"] = new[] { "DOUBLE CLAY LAUNCH!", "DOUBLÉ DE PLATEAUX !", "DOPPELWURF!", "DOPPIO LANCIO!", "¡LANZAMIENTO DOBLE!", "LANÇAMENTO DUPLO!" },
            ["bt_end_board"] = new[]
            {
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>FINAL SCORE: {2} PTS</color>\nBEST ON MAP: <color=#5CE6FF>{3} PTS</color>\nCLAYS SMASHED: {4}  •  ACCURACY: {5}%",
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>SCORE FINAL : {2} PTS</color>\nRECORD DU DÉCOR : <color=#5CE6FF>{3} PTS</color>\nPLATEAUX ÉCLATÉS : {4}  •  PRÉCISION : {5}%",
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>ENDSTAND: {2} PKT</color>\nREKORD: <color=#5CE6FF>{3} PKT</color>\nTONTAUBEN: {4}  •  TREFFER: {5}%",
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>PUNTEGGIO: {2} PT</color>\nRECORD: <color=#5CE6FF>{3} PT</color>\nPIATTELLI: {4}  •  PRECISIONE: {5}%",
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>PUNTUACIÓN: {2} PTS</color>\nRÉCORD: <color=#5CE6FF>{3} PTS</color>\nPLATOS: {4}  •  PRECISIÓN: {5}%",
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>PONTUAÇÃO: {2} PTS</color>\nRECORDE: <color=#5CE6FF>{3} PTS</color>\nPRATOS: {4}  •  PRECISÃO: {5}%"
            },

            // Tower Defense Zombies HUD & Summary
            ["zd_hud_line"] = new[] { "SCORE: {0}  •  WAVE {1}\nZOMBIES: {2}  •  NEXT WEAPON: {3}", "SCORE : {0}  •  VAGUE {1}\nZOMBIES : {2}  •  ARME SUIV. : {3}", "PUNKTE: {0}  •  WELLE {1}\nZOMBIES: {2}  •  NÄCHSTE WAFFE: {3}", "PUNTI: {0}  •  ONDATA {1}\nZOMBIE: {2}  •  PROSSIMA ARMA: {3}", "PUNTOS: {0}  •  OLEADA {1}\nZOMBIS: {2}  •  SIG. ARMA: {3}", "PONTOS: {0}  •  ONDA {1}\nZUMBIS: {2}  •  PRÓX. ARMA: {3}" },
            ["zd_max_tier"] = new[] { "MAX!", "MAX !", "MAX!", "MAX!", "¡MÁX!", "MÁX!" },
            ["zd_start"] = new[] { "ZOMBIE INVASION 360°! Move around & don't let them touch you!", "INVASION ZOMBIE 360° ! Bougez autour de vous et ne les laissez pas vous toucher !", "ZOMBIE-INVASION 360°! Beweg dich & lass sie nicht an dich ran!", "INVASIONE ZOMBIE 360°! Muoviti e non farti toccare!", "¡INVASIÓN ZOMBI 360°! ¡Muévete y no dejes que te toquen!", "INVASÃO ZUMBI 360°! Mova-se e não deixe que te toquem!" },
            ["zd_upgrade"] = new[] { "WEAPON UPGRADED: {0}!", "ARME ÉVOLUÉE : {0} !", "WAFFEN-UPGRADE: {0}!", "ARMA POTENZIATA: {0}!", "¡ARMA MEJORADA: {0}!", "ARMA EVOLUÍDA: {0}!" },
            ["zd_wave_up"] = new[] { "HORDE WAVE {0} INCOMING!", "VAGUE DE ZOMBIES {0} !", "ZOMBIE-WELLE {0} KOMMT!", "ONDATA ZOMBIE {0} IN ARRIVO!", "¡OLEADA ZOMBI {0} EN CAMINO!", "ONDA ZUMBI {0} CHEGANDO!" },
            ["zd_devoured"] = new[] { "YOU WERE DEVOURED!", "VOUS AVEZ ÉTÉ DÉVORÉ !", "DU WURDEST ZERFLEISCHT!", "SEI STATO DIVORATO!", "¡HAS SIDO DEVORADO!", "VOCÊ FOI DEVORADO!" },
            ["zd_end_board"] = new[]
            {
                "<color=#FF5555>SURVIVED {0} WAVES</color>\n<color=#FFD84D>FINAL SCORE: {1} PTS</color>\nBEST RECORD: <color=#5CE6FF>{2} PTS</color>\nZOMBIES KILLED: {3}  •  WEAPON: {4}",
                "<color=#FF5555>SURVÉCU {0} VAGUES</color>\n<color=#FFD84D>SCORE FINAL : {1} PTS</color>\nRECORD : <color=#5CE6FF>{2} PTS</color>\nZOMBIES ÉLIMINÉS : {3}  •  ARME : {4}",
                "<color=#FF5555>{0} WELLEN ÜBERLEBT</color>\n<color=#FFD84D>ENDSTAND: {1} PKT</color>\nREKORD: <color=#5CE6FF>{2} PKT</color>\nZOMBIES: {3}  •  WAFFE: {4}",
                "<color=#FF5555>SOPRAVVISSUTO {0} ONDATE</color>\n<color=#FFD84D>PUNTEGGIO: {1} PT</color>\nRECORD: <color=#5CE6FF>{2} PT</color>\nZOMBIE: {3}  •  ARMA: {4}",
                "<color=#FF5555>{0} OLEADAS SOBREVIVIDAS</color>\n<color=#FFD84D>PUNTUACIÓN: {1} PTS</color>\nRÉCORD: <color=#5CE6FF>{2} PTS</color>\nZOMBIS: {3}  •  ARMA: {4}",
                "<color=#FF5555>{0} ONDAS SOBREVIVIDAS</color>\n<color=#FFD84D>PONTUAÇÃO: {1} PTS</color>\nRECORDE: <color=#5CE6FF>{2} PTS</color>\nZUMBIS: {3}  •  ARMA: {4}"
            },
            ["zd_hint_behind"] = new[] { "ZOMBIE BEHIND YOU!", "ZOMBIE DERRIÈRE VOUS !", "ZOMBIE HINTER DIR!", "ZOMBIE DIETRO DI TE!", "¡ZOMBI DETRÁS DE TI!", "ZUMBI ATRÁS DE VOCÊ!" },
            ["zd_hint_left"] = new[] { "<< ZOMBIE ON THE LEFT!", "<< ZOMBIE À GAUCHE !", "<< ZOMBIE LINKS!", "<< ZOMBIE A SINISTRA!", "<< ¡ZOMBI A LA IZQUIERDA!", "<< ZUMBI À ESQUERDA!" },
            ["zd_hint_right"] = new[] { "ZOMBIE ON THE RIGHT! >>", "ZOMBIE À DROITE ! >>", "ZOMBIE RECHTS! >>", "ZOMBIE A DESTRA! >>", "¡ZOMBI A LA DERECHA! >>", "ZUMBI À DIREITA! >>" },

            // Multi Duck Hunt 3D
            ["mduck_stolen"] = new[] { "CLAIMED BY {0}!", "PRIS PAR {0} !", "GEHOLT VON {0}!", "PRESO DA {0}!", "¡TOMADO POR {0}!", "PEGO POR {0}!" },
            ["mduck_lobby_hdr"] = new[] { "DUCK HUNT MULTI 3D", "DUCK HUNT MULTI 3D", "DUCK HUNT MULTI 3D", "DUCK HUNT MULTI 3D", "DUCK HUNT MULTI 3D", "DUCK HUNT MULTI 3D" },
            ["mduck_settings_lbl"] = new[] { "MATCH SETTINGS (HOST)", "OPTIONS DE PARTIE (HÔTE)", "SPIELOPTIONEN (HOST)", "OPZIONI PARTITA (HOST)", "AJUSTES (ANFITRIÓN)", "OPÇÕES (HOST)" },
            ["end_title"] = new[] { "MATCH OVER", "PARTIE TERMINÉE", "SPIEL VORBEI", "PARTITA TERMINATA", "PARTIDA TERMINADA", "PARTIDA ENCERRADA" },
            ["end_new_record"] = new[] { "NEW RECORD: {0} PTS!", "NOUVEAU RECORD : {0} PTS !", "NEUER REKORD: {0} PKT!", "NUOVO RECORD: {0} PT!", "¡NUEVO RÉCORD: {0} PTS!", "NOVO RECORDE: {0} PTS!" },
            ["end_board"] = new[]
            {
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>FINAL SCORE: {2} PTS</color>\nBEST ON MAP: <color=#5CE6FF>{3} PTS</color>\nDUCKS: {4}  •  ACCURACY: {5}%  •  COMBO: x{6}",
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>SCORE FINAL : {2} PTS</color>\nRECORD DU DÉCOR : <color=#5CE6FF>{3} PTS</color>\nCANARDS : {4}  •  PRÉCISION : {5}%  •  COMBO : x{6}",
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>ENDSTAND: {2} PKT</color>\nSTRECKENREKORD: <color=#5CE6FF>{3} PKT</color>\nENTEN: {4}  •  TREFFER: {5}%  •  COMBO: x{6}",
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>PUNTEGGIO FINALE: {2} PT</color>\nRECORD MAPPA: <color=#5CE6FF>{3} PT</color>\nANATRE: {4}  •  PRECISIONE: {5}%  •  COMBO: x{6}",
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>PUNTUACIÓN FINAL: {2} PTS</color>\nRÉCORD DEL MAPA: <color=#5CE6FF>{3} PTS</color>\nPATOS: {4}  •  PRECISIÓN: {5}%  •  COMBO: x{6}",
                "<color=#FFD84D>{0}</color>  •  <color=#5CE6FF>{1}</color>\n<color=#FFD84D>PONTUAÇÃO FINAL: {2} PTS</color>\nRECORDE DO MAPA: <color=#5CE6FF>{3} PTS</color>\nPATOS: {4}  •  PRECISÃO: {5}%  •  COMBO: x{6}"
            },
            ["rank_master"] = new[] { "MASTER HUNTER", "MAÎTRE CHASSEUR", "MEISTERJÄGER", "MAESTRO CACCIATORE", "MAESTRO CAZADOR", "MESTRE CAÇADOR" },
            ["rank_gold"] = new[] { "GOLD MEDAL", "MÉDAILLE D'OR", "GOLDMEDAILLE", "MEDAGLIA D'ORO", "MEDALLA DE ORO", "MEDALHA DE OURO" },
            ["rank_silver"] = new[] { "SILVER MEDAL", "MÉDAILLE D'ARGENT", "SILBERMEDAILLE", "MEDAGLIA D'ARGENTO", "MEDALLA DE PLATA", "MEDALHA DE PRATA" },
            ["rank_bronze"] = new[] { "BRONZE MEDAL", "MÉDAILLE DE BRONZE", "BRONZEMEDAILLE", "MEDAGLIA DI BRONZO", "MEDALLA DE BRONCE", "MEDALHA DE BRONZE" },
            ["rank_novice"] = new[] { "APPRENTICE HUNTER", "APPRENTI CHASSEUR", "JUNIOR-JÄGER", "APPRENDISTA", "APRENDIZ", "APRENDIZ" },
            ["trap_popup"] = new[] { "TRAP!", "PIÈGE !", "FALLE!", "TRAPPOLA!", "¡TRAMPA!", "ARMADILHA!" },

            // GitHub Releases Auto-Updater
            ["upd_header"] = new[] { "UPDATE AVAILABLE", "MISE À JOUR DISPONIBLE", "UPDATE VERFÜGBAR", "AGGIORNAMENTO DISPONIBILE", "ACTUALIZACIÓN DISPONIBLE", "ATUALIZAÇÃO DISPONÍVEL" },
            ["upd_btn_install"] = new[] { "UPDATE NOW", "METTRE À JOUR", "AKTUALISIEREN", "AGGIORNA", "ACTUALIZAR", "ATUALIZAR" },
            ["upd_btn_later"] = new[] { "LATER", "PLUS TARD", "SPÄTER", "PIÙ TARDI", "MÁS TARDE", "MAIS TARDE" },
            ["upd_btn_cancel"] = new[] { "CANCEL", "ANNULER", "ABBRECHEN", "ANNULLA", "CANCELAR", "CANCELAR" },
            ["upd_btn_retry"] = new[] { "RETRY", "RÉESSAYER", "ERNEUT", "RIPROVA", "REINTENTAR", "TENTAR NOVAMENTE" },
            ["upd_btn_browser"] = new[] { "BROWSER", "NAVIGATEUR", "BROWSER", "BROWSER", "NAVEGADOR", "NAVEGADOR" },
            ["upd_badge_new"] = new[] { "UPDATE v{0}", "MAJ v{0}", "UPDATE v{0}", "AGG. v{0}", "ACT. v{0}", "ATUAL. v{0}" },
            ["upd_checking"] = new[] { "Checking for updates...", "Recherche de mise à jour...", "Suche nach Updates...", "Ricerca aggiornamenti...", "Buscando actualizaciones...", "Procurando atualizações..." },
            ["upd_up_to_date"] = new[] { "WildShot AR v{0} is up to date!", "WildShot AR v{0} est à jour !", "WildShot AR v{0} ist aktuell!", "WildShot AR v{0} è aggiornato!", "¡WildShot AR v{0} está al día!", "WildShot AR v{0} está atualizado!" },
            ["upd_check_failed"] = new[] { "Could not check for updates (offline?).", "Impossible de vérifier les mises à jour (hors-ligne ?).", "Updates konnten nicht geprüft werden (offline?).", "Impossibile cercare aggiornamenti (offline?).", "No se pudo comprobar (¿sin conexión?).", "Falha ao verificar atualizações (offline?)." },
            ["upd_downloading"] = new[] { "Downloading: {0}%  ({1:F1} / {2:F1} MB)", "Téléchargement : {0}%  ({1:F1} / {2:F1} Mo)", "Download: {0}%  ({1:F1} / {2:F1} MB)", "Download: {0}%  ({1:F1} / {2:F1} MB)", "Descargando: {0}%  ({1:F1} / {2:F1} MB)", "Baixando: {0}%  ({1:F1} / {2:F1} MB)" },
            ["upd_downloading_indet"] = new[] { "Downloading... ({0:F1} MB)", "Téléchargement... ({0:F1} Mo)", "Download... ({0:F1} MB)", "Download... ({0:F1} MB)", "Descargando... ({0:F1} MB)", "Baixando... ({0:F1} MB)" },
            ["upd_verifying"] = new[] { "Verifying APK...", "Vérification de l'APK...", "APK wird geprüft...", "Verifica APK...", "Verificando APK...", "Verificando APK..." },
            ["upd_launching_installer"] = new[] { "Opening Android installer...", "Ouverture de l'installeur Android...", "Android-Installer wird geöffnet...", "Apertura programma di installazione...", "Abriendo instalador de Android...", "Abrindo instalador do Android..." },
            ["upd_permission_needed"] = new[] { "Allow 'Install unknown apps' for WildShot AR, then return here.", "Autorisez « Installer des applis inconnues » pour WildShot AR, puis revenez ici.", "Erlaube „Unbekannte Apps installieren“ für WildShot AR und kehre zurück.", "Consenti «Installa app sconosciute» per WildShot AR e torna qui.", "Permite «Instalar apps desconocidas» para WildShot AR y vuelve aquí.", "Permita «Instalar apps desconhecidos» para WildShot AR e volte aqui." },
            ["upd_download_failed"] = new[] { "Download failed. Retry or open in browser.", "Échec du téléchargement. Réessayez ou ouvrez dans le navigateur.", "Download fehlgeschlagen. Erneut versuchen oder Browser öffnen.", "Download non riuscito. Riprova o apri nel browser.", "Descarga fallida. Reintenta o abre en el navegador.", "Falha no download. Tente novamente ou abra no navegador." },
            ["upd_fallback_browser"] = new[] { "Opening download in browser...", "Ouverture du téléchargement dans le navigateur...", "Download wird im Browser geöffnet...", "Apertura download nel browser...", "Abriendo descarga en el navegador...", "Abrindo download no navegador..." },
            ["upd_cancelled"] = new[] { "Download cancelled.", "Téléchargement annulé.", "Download abgebrochen.", "Download annullato.", "Descarga cancelada.", "Download cancelado." }
        };
    }
}
