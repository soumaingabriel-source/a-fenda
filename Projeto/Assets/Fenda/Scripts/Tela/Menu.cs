using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fenda
{
    /// <summary>Menu inicial, sala de espera, pausa, opções, recompensa, votação, tela final e debug.</summary>
    public sealed class Menu : MonoBehaviour
    {
        enum Tela { Nada, Entrar, Opcoes, Creditos, Debug, Ranking, Conquistas }

        static Menu s_me;
        static bool s_pause;
        static Tela s_screen;
        Camera _camera;
        AudioSource _ambience, _music;
        int _ambienceOf = -1;
        List<string> _addresses;
        string _ip, _name;
        float _connecting, _fps = 60f, _deal;
        int _debugPath;
        Melhoria[] _dealt;

        static Partida Match => Partida.Atual;
        static bool InGame => Jogador.Local != null && Match != null;

        /// <summary>Alguma tela precisa do mouse, então o jogador não anda nem atira.</summary>
        public static bool Blocks
        {
            get
            {
                if (!InGame) return true;
                if (s_pause || s_screen != Tela.Nada) return true;
                Fase phase = Match.Fase.Value;
                return phase == Fase.Fim || phase == Fase.Votacao || phase is Fase.Recompensa or Fase.Loja && Jogador.Local.Escolhendo.Value;
            }
        }

        public static void OnPlayerSpawned()
        {
            s_pause = false;
            s_screen = Tela.Nada;
            if (s_me != null && s_me._camera != null) s_me._camera.gameObject.SetActive(false);
            Recapture();
        }

        public static string TelaAberta => s_screen.ToString();
        public static void Recapture() => Entrada.Lock(!Blocks);

        void Awake()
        {
            s_me = this;
            s_pause = false;
            s_screen = Tela.Nada;
            Config.Current.Apply();
            _ip = Config.Current.lastIp;
            _name = Config.Current.nickname;
            var host = new GameObject("Camera do menu") { tag = "MainCamera" };
            _camera = host.AddComponent<Camera>();
            _camera.fieldOfView = 62f; _camera.nearClipPlane = 0.05f; _camera.farClipPlane = 220f;
            host.AddComponent<AudioListener>();
            Config.Current.ApplyTo(_camera);
            _ambience = gameObject.AddComponent<AudioSource>();
            _ambience.loop = true; _ambience.spatialBlend = 0f; _ambience.volume = 0f;
            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true; _music.spatialBlend = 0f; _music.volume = 0f;
            Mundo.Montar(0, 0);
            Entrada.Lock(false);
        }

        bool _windowApplied;

        void Start()
        {
            if (!s_window && !Config.Flag("-piloto") && Config.Argument("-screen-width") == null) Config.Current.ApplyWindow();
            s_window = true;
            ProceduralAudio.Aquecer();
            TesteTeclado.Comecar();
            TesteControle.Comecar();
            if (Config.Argument("-telas") != null) StartCoroutine(Fotografar(Config.Argument("-telas")));
            Testes.Comecar(this);
        }
        static bool s_window;

        /// <summary>Teste: fotografa cada tela do menu e fecha.</summary>
        System.Collections.IEnumerator Fotografar(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            foreach (Tela screen in new[] { Tela.Nada, Tela.Entrar, Tela.Opcoes, Tela.Creditos, Tela.Ranking, Tela.Conquistas })
                for (int tab = 0; tab < (screen == Tela.Opcoes ? Abas.Length : 1); tab++)
                {
                    s_screen = screen;
                    s_options = tab;
                    yield return new WaitForSeconds(1.2f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, $"tela_{(int)screen}_{tab}.png"));
                    yield return new WaitForSeconds(0.4f);
                }
            Application.Quit();
        }

        void Update()
        {
            if (Partida.Atual == null) Ranking.Tick();
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.05f);
            Transform eye = InGame ? Jogador.Local.Cam.transform : _camera.transform;
            if (!InGame && _camera.gameObject.activeSelf)
            {
                float a = Time.time * 4f;
                eye.position = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 9f, 3.4f + Mathf.Sin(Time.time * 0.3f) * 0.4f, -9f + Mathf.Cos(a * Mathf.Deg2Rad) * 3f);
                eye.rotation = Quaternion.LookRotation(new Vector3(0f, 3.4f, 11f) - eye.position);
                Mundo.AplicarClima(0f);
            }
            Mundo.Tick(eye.position);
            Falas.Tick();
            Ambience();
            Music();
            Testes.Tick();
            if (Sessao.Atual != null && Sessao.Atual.IsRunning && !InGame) _connecting += Time.unscaledDeltaTime; else _connecting = 0f;

            Entrada.Tick();
            Keyboard keys = Keyboard.current;
            if (Piloto.On) return;
            if (s_binding >= 0) { Escutar(keys); return; }
            if (Gamepad.current != null) Controle(Gamepad.current);
            if (keys == null) return;
            if (InGame)
            {
                if (Match.Fase.Value == Fase.Lobby && keys.gKey.wasPressedThisFrame && !Blocks) TrocarPerigo();
                if (Match.Fase.Value == Fase.Loja && !s_pause && s_screen == Tela.Nada)
                {
                    if (keys.rKey.wasPressedThisFrame) Comprar(4);
                    else if (keys.eKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame) Comprar(5);
                }
                if (keys.escapeKey.wasPressedThisFrame)
                {
                    if (s_screen != Tela.Nada) s_screen = Tela.Nada; else s_pause = !s_pause;
                    Recapture();
                }
                if (keys.f1Key.wasPressedThisFrame && Match.IsServer) { s_screen = s_screen == Tela.Debug ? Tela.Nada : Tela.Debug; Recapture(); }
                if (Match.Fase.Value == Fase.Lobby && keys.fKey.wasPressedThisFrame) Jogador.Local.Pronto.Value = !Jogador.Local.Pronto.Value;
                int card = keys.digit1Key.wasPressedThisFrame ? 0 : keys.digit2Key.wasPressedThisFrame ? 1 : keys.digit3Key.wasPressedThisFrame ? 2 : keys.digit4Key.wasPressedThisFrame ? 3 : -1;
                if (card >= 0 && !s_pause && s_screen == Tela.Nada) Choose(card);
                if (!Blocks && !Entrada.Captured && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Entrada.Lock(true);
            }
            else if (keys.escapeKey.wasPressedThisFrame) s_screen = Tela.Nada;
        }

        void OnApplicationFocus(bool focus) { if (focus && InGame) Recapture(); }

        /// <summary>O host troca a dificuldade na sala de espera.</summary>
        static void TrocarPerigo()
        {
            if (!Match.IsServer || Match.Fase.Value != Fase.Lobby) return;
            Match.Perigo.Value = (byte)((Match.Perigo.Value + 1) % 3);
            Config.Current.danger = Match.Perigo.Value;
            Config.Current.Save();
            Sfx.Flat(ProceduralAudio.Hype(Match.Perigo.Value * 2), 0.3f);
        }

        static void Comprar(int slot)
        {
            if (Match.Fase.Value != Fase.Loja || !Jogador.Local.Escolhendo.Value || Match.LojaPrecos == null) return;
            if (slot < 5)
            {
                bool can = Jogador.Local.Cacos.Value >= Match.LojaPrecos[slot] && (slot > 2 || Match.LojaCartas[slot] != 255) && (slot != 3 || Jogador.Local.Hp.Value < Jogador.Local.Ficha.MaxHp);
                Sfx.Flat(can ? ProceduralAudio.Buy() : ProceduralAudio.Locked(), 0.5f);
                if (!can) return;
            }
            else Sfx.Flat(ProceduralAudio.Click(), 0.5f);
            Jogador.Local.ComprarRpc(slot);
        }

        static float s_navAt;
        static Vector2 s_navWay;

        /// <summary>Menus pelo controle: direcional anda, A confirma, B volta, Start pausa.</summary>
        void Controle(Gamepad pad)
        {
            if (InGame && pad.startButton.wasPressedThisFrame) { if (s_screen != Tela.Nada) s_screen = Tela.Nada; else s_pause = !s_pause; Recapture(); return; }
            if (!Blocks)
            {
                if (Match.Fase.Value != Fase.Lobby) return;
                if (pad.buttonNorth.wasPressedThisFrame) Jogador.Local.Pronto.Value = !Jogador.Local.Pronto.Value;
                if (pad.dpad.right.wasPressedThisFrame) TrocarPerigo();
                return;
            }
            if (pad.buttonEast.wasPressedThisFrame)
            {
                if (s_screen != Tela.Nada) { s_screen = Tela.Nada; if (_dirty) Config.Current.Save(); _dirty = false; if (InGame) Recapture(); }
                else if (InGame && s_pause) { s_pause = false; Recapture(); }
                return;
            }
            Vector2 stick = pad.leftStick.ReadValue() + pad.dpad.ReadValue(), way = stick.magnitude < 0.55f ? Vector2.zero : Mathf.Abs(stick.x) > Mathf.Abs(stick.y) ? new Vector2(Mathf.Sign(stick.x), 0f) : new Vector2(0f, Mathf.Sign(stick.y));
            if (way != Vector2.zero && (way != s_navWay || Time.unscaledTime > s_navAt)) { s_navAt = Time.unscaledTime + (way != s_navWay ? 0.38f : 0.11f); Ui.Andar(way); }
            s_navWay = way;
            if (pad.buttonSouth.wasPressedThisFrame) Ui.Apertar();
        }

        /// <summary>Esperando a nova tecla de uma ação.</summary>
        static void Escutar(Keyboard keys)
        {
            if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame) { s_binding = -1; return; }
            if (keys == null || !keys.anyKey.wasPressedThisFrame) return;
            foreach (UnityEngine.InputSystem.Controls.KeyControl k in keys.allKeys)
            {
                if (k == null || !k.wasPressedThisFrame) continue;
                if (k.keyCode is not (Key.Escape or Key.F1 or Key.Digit1 or Key.Digit2 or Key.Digit3 or Key.Digit4)) Entrada.Trocar((Acao)s_binding, k.keyCode);
                s_binding = -1;
                return;
            }
        }
        static int s_binding = -1, s_options;

        void Ambience()
        {
            int world = Mathf.Max(0, Mundo.Qual);
            if (world != _ambienceOf)
            {
                _ambience.volume = Mathf.MoveTowards(_ambience.volume, 0f, Time.unscaledDeltaTime * 0.6f);
                if (_ambience.volume > 0.01f && _ambience.isPlaying) return;
                _ambienceOf = world;
                _ambience.clip = ProceduralAudio.Ambience(world);
                _ambience.Play();
            }
            _ambience.volume = Mathf.MoveTowards(_ambience.volume, 0.3f * Config.Current.effects, Time.unscaledDeltaTime * 0.3f);
        }

        void Music()
        {
            // 0 silêncio, 1 a 3 os mundos, 8 menu, 9 chefe.
            int want = !InGame || Match.Fase.Value is Fase.Lobby or Fase.Loja ? 8 : Match.Fase.Value != Fase.Luta || Mundo.Qual < 1 ? 0 : Match.Sala.Value >= Mundo.SalasPorMundo || Inimigo.Todos.Exists(e => e.Grande) ? 9 : Mundo.Qual;
            float full = want == 0 ? 0f : (want == 8 ? 0.27f : want == 9 ? 0.36f : 0.33f) * Config.Current.music;
            if (want != _tune)
            {
                _music.volume = Mathf.MoveTowards(_music.volume, 0f, Time.unscaledDeltaTime * 0.45f);
                if (_music.volume > 0.005f && _music.isPlaying) return;
                _tune = want;
                if (want == 0) { _music.Stop(); return; }
                _music.clip = want switch { 8 => ProceduralAudio.MusicMenu(), 9 => ProceduralAudio.MusicBoss(), _ => ProceduralAudio.Music(want) };
                _music.Play();
            }
            _music.volume = Mathf.MoveTowards(_music.volume, full, Time.unscaledDeltaTime * (want == 8 ? 0.12f : 0.3f));
        }
        int _tune;

        static void Choose(int card)
        {
            if (Match.Fase.Value == Fase.Recompensa && Jogador.Local.Escolhendo.Value) { if (Match.MinhaOferta == null || card >= Match.MinhaOferta.Length) return; Sfx.Flat(ProceduralAudio.Pick(), 0.6f); Jogador.Local.EscolherRpc(card); }
            else if (Match.Fase.Value == Fase.Loja) Comprar(card);
            else if (Match.Fase.Value == Fase.Votacao && Match.Escolhida < 0 && card < (Match.Decidindo ? 2 : 3)) { Match.MeuVoto = card; Sfx.Flat(ProceduralAudio.Pick(), 0.5f); Jogador.Local.VotarRpc(card); }
        }

        // ---------- desenho ----------

        void OnGUI()
        {
            if (Testes.SemTela) return;
            Ui.NovoQuadro();
            if (!InGame) { MainMenu(); Conquistas.Aviso(); return; }
            Hud.Draw();
            Fase phase = Match.Fase.Value;
            if (phase == Fase.Lobby) Lobby();
            if (phase == Fase.Recompensa && Jogador.Local.Escolhendo.Value && Match.MinhaOferta != null) Reward();
            if (phase == Fase.Votacao && (Match.Bencoes != null || Match.Decidindo)) Vote();
            if (phase == Fase.Loja && Match.LojaPrecos != null) Shop();
            GUI.enabled = !s_pause && s_screen == Tela.Nada;
            if (phase == Fase.Fim) End();
            GUI.enabled = true;
            Conquistas.Aviso();
            if (Config.Current.showFps) Ui.Text(new Rect(Ui.W - 130f, Ui.H - 30f, 120f, 26f), $"{_fps:0} fps", 17f, Ui.Dim, TextAnchor.MiddleRight, false, true);
            if (s_screen == Tela.Opcoes) Options();
            else if (s_screen == Tela.Creditos) Credits();
            else if (s_screen == Tela.Ranking) Scores();
            else if (s_screen == Tela.Conquistas) Trophies();
            else if (s_screen == Tela.Debug) Cheats();
            else if (s_pause) Pause();
        }

        static void Title(float y)
        {
            Ui.Text(new Rect(118f, y, 900f, 120f), "A FENDA", 108f, new Color(0.96f, 0.9f, 1f), TextAnchor.MiddleLeft, true, true);
            Ui.Fill(new Rect(122f, y + 122f, 120f, 5f), new Color(1f, 0.55f, 0.2f)); Ui.Fill(new Rect(242f, y + 122f, 40f, 5f), new Color(0.7f, 0.35f, 1f)); Ui.Fill(new Rect(282f, y + 122f, 120f, 5f), new Color(0.2f, 0.8f, 1f));
        }

        void MainMenu()
        {
            if (Event.current.type == EventType.Repaint) for (int i = 0; i < 8; i++) Ui.Fill(new Rect(0f, 0f, 860f - i * 90f, Ui.H), new Color(0.02f, 0.01f, 0.05f, 0.13f));
            Title(130f);
            Sessao net = Sessao.Atual;
            if (net == null) return;
            string message = Sessao.Message;
            if (net.IsRunning)
            {
                Ui.Text(new Rect(122f, 330f, 700f, 40f), "Conectando" + new string('.', 1 + (int)(_connecting * 2f) % 3), 30f, Color.white);
                if (Ui.Button(new Rect(122f, 390f, 260f, 58f), "Cancelar")) net.Leave();
                return;
            }
            if (s_screen == Tela.Opcoes) { Options(); return; }
            if (s_screen == Tela.Creditos) { Credits(); return; }
            if (s_screen == Tela.Ranking) { Scores(); return; }
            if (s_screen == Tela.Conquistas) { Trophies(); return; }
            float y = 320f;
            Ui.Text(new Rect(122f, y, 200f, 50f), "Seu nome", 22f, Ui.Dim);
            string typed = Ui.Field(new Rect(260f, y, 320f, 50f), _name, 16);
            if (typed != _name) { _name = typed; }
            y += 78f;
            if (s_screen == Tela.Entrar)
            {
                Ui.Text(new Rect(122f, y, 600f, 34f), "IP de quem hospedou (no Radmin VPN começa com 26.)", 20f, Ui.Dim);
                _ip = Ui.Field(new Rect(122f, y + 40f, 458f, 58f), _ip, 24);
                bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
                if (Ui.Button(new Rect(122f, y + 114f, 300f, 64f), "Entrar", true) || enter) { SaveName(); Config.Current.lastIp = _ip.Trim(); Config.Current.Save(); net.Join(_ip); }
                if (Ui.Button(new Rect(434f, y + 114f, 146f, 64f), "Voltar")) s_screen = Tela.Nada;
                y += 196f;
            }
            else
            {
                if (Ui.Button(new Rect(122f, y, 458f, 66f), "Hospedar (ou jogar só)", true)) { SaveName(); net.Host(); }
                if (Ui.Button(new Rect(122f, y + 76f, 458f, 56f), "Entrar por IP")) s_screen = Tela.Entrar;
                if (Ui.Button(new Rect(122f, y + 142f, 458f, 56f), "Ranking")) s_screen = Tela.Ranking;
                if (Ui.Button(new Rect(122f, y + 208f, 458f, 56f), $"Conquistas   {Conquistas.Quantas}/{Conquistas.Todas.Length}")) s_screen = Tela.Conquistas;
                if (Ui.Button(new Rect(122f, y + 274f, 458f, 56f), "Opções")) s_screen = Tela.Opcoes;
                if (Ui.Button(new Rect(122f, y + 340f, 458f, 56f), "Créditos")) s_screen = Tela.Creditos;
                if (Ui.Button(new Rect(122f, y + 406f, 458f, 56f), "Sair")) Application.Quit();
                y += 482f;
            }
            if (!string.IsNullOrEmpty(message)) { Ui.Fill(new Rect(122f, y, 640f, 62f), new Color(0.35f, 0.06f, 0.05f, 0.85f), 6f); Ui.Text(new Rect(140f, y, 604f, 62f), message, 21f, Color.white); }
            Ui.Text(new Rect(122f, Ui.H - 50f, 500f, 30f), "versão " + Application.version, 17f, Ui.Dim);
        }

        void SaveName()
        {
            Config.Current.nickname = Config.CleanName(_name);
            _name = Config.Current.nickname;
            Config.Current.Save();
        }

        void Lobby()
        {
            float x = Ui.W - 470f, y = 40f;
            _addresses ??= Sessao.LocalAddresses();
            Ui.Fill(new Rect(x, y, 430f, Match.IsServer ? 150f + _addresses.Count * 28f : 74f), Ui.Panel, 8f);
            Ui.Text(new Rect(x + 20f, y + 12f, 390f, 30f), Match.IsServer ? "Sala aberta. Passe para os amigos:" : "Sala de espera", 20f, Ui.Dim);
            if (Match.IsServer)
            {
                Ui.Text(new Rect(x + 20f, y + 44f, 390f, 40f), $"Porta {Sessao.Port} (UDP)", 27f, Ui.Accent, TextAnchor.MiddleLeft, true);
                for (int i = 0; i < _addresses.Count; i++) Ui.Text(new Rect(x + 20f, y + 88f + i * 28f, 390f, 28f), _addresses[i], 20f, _addresses[i].Contains("Radmin") ? Color.white : Ui.Dim);
                Ui.Text(new Rect(x + 20f, y + 94f + _addresses.Count * 28f, 390f, 48f), "Sem amigo online? Marque pronto e vá sozinho.", 17f, Ui.Dim);
                y += 150f + _addresses.Count * 28f;
            }
            else { Ui.Text(new Rect(x + 20f, y + 38f, 390f, 28f), "O jogo começa quando todos marcarem pronto.", 18f, Color.white); y += 74f; }
            y += 14f;
            foreach (Jogador p in Jogador.Todos)
            {
                Ui.Fill(new Rect(x, y, 430f, 46f), Ui.Panel, 6f);
                Ui.Text(new Rect(x + 20f, y, 260f, 46f), p.Nome, 21f, Color.white, TextAnchor.MiddleLeft, p.IsOwner);
                Ui.Text(new Rect(x + 230f, y, 180f, 46f), p.Pronto.Value ? "PRONTO" : "esperando", 19f, p.Pronto.Value ? Ui.Good : Ui.Dim, TextAnchor.MiddleRight, p.Pronto.Value);
                y += 52f;
            }
            y += 12f;
            int hard = Match.Perigo.Value;
            Ui.Fill(new Rect(x, y, 430f, 84f), Ui.Panel, 8f);
            Ui.Fill(new Rect(x, y, 6f, 84f), Perigos.Cor[hard], 3f);
            Ui.Text(new Rect(x + 20f, y + 6f, 390f, 40f), Perigos.Nome[hard], 30f, Perigos.Cor[hard], TextAnchor.MiddleLeft, true);
            if (Match.IsServer) Ui.Text(new Rect(x + 200f, y + 6f, 210f, 40f), (Entrada.NoControle ? "direcional →" : "G") + " troca", 18f, Ui.Dim, TextAnchor.MiddleRight);
            Ui.Text(new Rect(x + 20f, y + 46f, 390f, 30f), Perigos.Texto[hard], 18f, Ui.Dim);
            Podio();
            Training();
            bool mine = Jogador.Local.Pronto.Value;
            string key = Entrada.NoControle ? "Y" : "F";
            Ui.Text(new Rect(0f, Ui.H - 150f, Ui.W, 54f), mine ? $"Você está pronto. {key} para desmarcar." : $"Aperte {key} quando estiver pronto", 38f, mine ? Ui.Good : Color.white, TextAnchor.MiddleCenter, true, true);
        }

        /// <summary>Quadro de treino: risca o que você já fez na sala de espera.</summary>
        static void Training()
        {
            Jogador.Licao done = Jogador.Local.Fez;
            float x = 30f, h = 44f + 5 * 38f + 14f, y = Ui.H - h - 30f;
            Ui.Fill(new Rect(x, y, 430f, h), Ui.Panel, 8f);
            bool all = done == Jogador.Licao.Tudo;
            Ui.Text(new Rect(x + 20f, y + 6f, 390f, 36f), all ? "Aquecimento feito!" : "Aquecimento", 22f, all ? Ui.Good : Ui.Accent, TextAnchor.MiddleLeft, true);
            string slide = Entrada.Nome(Acao.Deslizar);
            string walk = Entrada.NoControle ? "Analógico" : $"{Entrada.Nome(Acao.Frente)}{Entrada.Nome(Acao.Esquerda)}{Entrada.Nome(Acao.Tras)}{Entrada.Nome(Acao.Direita)}";
            (string key, string what)[] rows = { (walk, "andar"), (Entrada.Nome(Acao.Pular), "pular"), (Entrada.Nome(Acao.Esquivar), "esquivar"), (slide + " andando", "deslizar"), (slide + " no ar", "pancada no chão") };
            for (int i = 0; i < 5; i++)
            {
                bool ok = ((int)done & 1 << i) != 0;
                float at = y + 46f + i * 38f;
                Ui.Fill(new Rect(x + 20f, at + 8f, 18f, 18f), ok ? Ui.Good : new Color(1f, 1f, 1f, 0.16f), 5f);
                Ui.Text(new Rect(x + 52f, at, 170f, 34f), rows[i].key, 19f, ok ? Ui.Dim : Color.white, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(x + 220f, at, 200f, 34f), rows[i].what, 19f, ok ? Ui.Dim : Color.white);
            }
        }

        static void Trophies()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), new Color(0.01f, 0.01f, 0.03f, 0.5f));
            float w = Mathf.Min(1360f, Ui.W - 100f), x = (Ui.W - w) * 0.5f, y = 150f;
            Ui.Fill(new Rect(x - 30f, 60f, w + 60f, 900f), Ui.Panel, 12f);
            Ui.Text(new Rect(x, 76f, 900f, 56f), $"Conquistas   {Conquistas.Quantas} de {Conquistas.Todas.Length}", 38f, Color.white, TextAnchor.MiddleLeft, true);
            float cw = (w - 24f) / 3f;
            for (int i = 0; i < Conquistas.Todas.Length; i++)
            {
                Conquistas.Item item = Conquistas.Todas[i];
                bool has = Conquistas.Tem(item.Id);
                var r = new Rect(x + i % 3 * (cw + 12f), y + i / 3 * 73f, cw, 66f);
                Ui.Fill(r, has ? new Color(0.93f, 0.66f, 0.24f, 0.16f) : new Color(1f, 1f, 1f, 0.035f), 6f);
                Ui.Text(new Rect(r.x + 8f, r.y, 60f, r.height), has ? "★" : "☆", 34f, has ? Ui.Accent : new Color(1f, 1f, 1f, 0.25f), TextAnchor.MiddleCenter);
                Ui.Text(new Rect(r.x + 74f, r.y + 5f, cw - 84f, 30f), item.Nome, 22f, has ? Color.white : Ui.Dim, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(r.x + 74f, r.y + 35f, cw - 84f, 26f), item.Texto, 16f, Ui.Dim);
            }
            string[,] stats = Conquistas.Numeros();
            float sw = w / stats.GetLength(0);
            for (int i = 0; i < stats.GetLength(0); i++)
            {
                Ui.Text(new Rect(x + i * sw, 756f, sw, 46f), stats[i, 1], 32f, Ui.Accent, TextAnchor.MiddleCenter, true);
                Ui.Text(new Rect(x + i * sw, 800f, sw, 28f), stats[i, 0], 18f, Ui.Dim, TextAnchor.MiddleCenter);
            }
            if (Ui.Button(new Rect(x, 870f, 300f, 62f), "Voltar", true)) { s_screen = Tela.Nada; if (InGame) Recapture(); }
        }

        /// <summary>O mercador: três cartas com preço, cura e troca.</summary>
        void Shop()
        {
            Jogador me = Jogador.Local;
            if (!me.Escolhendo.Value) { Waiting("Ainda comprando", Jogador.Todos.FindAll(p => p.Escolhendo.Value)); return; }
            if (_stall != Match.LojaCartas) { if (_stall == null || _dealt != null) _deal = Time.unscaledTime; _stall = Match.LojaCartas; _dealt = null; }
            int[] prices = Match.LojaPrecos;
            var cards = new Carta[3];
            for (int i = 0; i < 3; i++) cards[i] = _stall[i] == 255 ? new Carta { Titulo = "Vendido", Texto = "Volte sempre.", Selo = "", Cor = new Color(0.3f, 0.3f, 0.35f) } : Dados.Descrever((Melhoria)_stall[i], me.Classe, me.Ficha);
            int pick = Cards("O mercador da Fenda", cards);
            Color violet = new Color(0.8f, 0.55f, 1f);
            Ui.Text(new Rect(0f, 212f, Ui.W, 40f), $"Você tem {me.Cacos.Value} cacos", 28f, violet, TextAnchor.MiddleCenter, true, true);
            float gap = 34f, w = CardWidth(3, gap), x = Ui.W * 0.5f - (w * 3f + gap * 2f) * 0.5f;
            for (int i = 0; i < 3; i++) if (_stall[i] != 255) Ui.Text(new Rect(x + i * (w + gap), 680f, w, 44f), prices[i] + " cacos", 30f, me.Cacos.Value >= prices[i] ? violet : Ui.Bad, TextAnchor.MiddleCenter, true, true);
            if (pick >= 0) Comprar(pick);
            GUI.enabled = !s_pause && s_screen == Tela.Nada;
            float bw = 330f, bx = Ui.W * 0.5f - (bw * 3f + 40f) * 0.5f;
            if (Ui.Button(new Rect(bx, 760f, bw, 64f), $"4   Curar   {prices[3]}", false, false, 24f, me.Cacos.Value >= prices[3] && me.Vivo && me.Hp.Value < me.Ficha.MaxHp)) Comprar(3);
            if (Ui.Button(new Rect(bx + bw + 20f, 760f, bw, 64f), $"R   Trocar as cartas   {prices[4]}", false, false, 24f, me.Cacos.Value >= prices[4])) Comprar(4);
            if (Ui.Button(new Rect(bx + (bw + 20f) * 2f, 760f, bw, 64f), "E   Seguir viagem", true)) Comprar(5);
            GUI.enabled = true;
            Waiting("Ainda comprando", Jogador.Todos.FindAll(p => p.Escolhendo.Value), 850f);
        }
        byte[] _stall;

        /// <summary>Os cinco melhores da turma, na sala de espera.</summary>
        static void Podio()
        {
            List<Registro> best = Ranking.Lista(0);
            if (best.Count == 0) return;
            float x = 30f, y = 40f + 62f * Mathf.Max(0, Jogador.Todos.Count - 1);
            int n = Mathf.Min(5, best.Count);
            Ui.Fill(new Rect(x, y, 430f, 56f + n * 50f), Ui.Panel, 8f);
            Ui.Text(new Rect(x + 20f, y + 8f, 390f, 36f), "Recordes", 22f, Ui.Accent, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < n; i++)
            {
                float at = y + 48f + i * 50f;
                Ui.Text(new Rect(x + 20f, at, 240f, 26f), $"{i + 1}º  {best[i].nome}", 20f, Color.white, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(x + 230f, at, 180f, 26f), Pontuacao.Escreve(best[i].pontos), 20f, Ui.Accent, TextAnchor.MiddleRight, true);
                Ui.Text(new Rect(x + 52f, at + 23f, 360f, 22f), $"{best[i].FoiAte}  ·  {Dados.Nome[best[i].classe]}", 15f, Ui.Dim);
            }
        }

        static int s_tab, s_page;

        static void Scores()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), new Color(0.01f, 0.01f, 0.03f, 0.5f));
            float w = Mathf.Min(1360f, Ui.W - 100f), x = (Ui.W - w) * 0.5f, y = 150f;
            Ui.Fill(new Rect(x - 30f, 60f, w + 60f, 900f), Ui.Panel, 12f);
            Ui.Text(new Rect(x, 76f, 400f, 56f), "Ranking", 38f, Color.white, TextAnchor.MiddleLeft, true);
            string[] tabs = { "Melhores runs", "Sozinho", "Em grupo", "Jogadores" };
            for (int i = 0; i < 4; i++) if (Ui.Button(new Rect(x + w - 722f + i * 182f, 80f, 176f, 48f), tabs[i], false, s_tab == i, 20f)) { s_tab = i; s_page = 0; }
            if (s_tab == 3) { Players(x, y, w); return; }
            List<Registro> list = Ranking.Lista(s_tab);
            float[] cols = { 0f, 0.055f, 0.235f, 0.375f, 0.605f, 0.815f, 0.89f };
            string[] heads = { "", "Jogador", "Pontos", "Foi até", "Classe", "Tempo", "Data" };
            for (int i = 0; i < 7; i++) Ui.Text(new Rect(x + 16f + w * cols[i], y, 300f, 32f), heads[i], 18f, Ui.Dim);
            y += 38f;
            const int rows = 12;
            int pages = Mathf.Max(1, (list.Count + rows - 1) / rows);
            s_page = Mathf.Clamp(s_page, 0, pages - 1);
            if (list.Count == 0) Ui.Text(new Rect(x, 380f, w, 90f), "Ninguém por aqui ainda.\nTermine uma run e o resultado aparece nesta lista.", 24f, Ui.Dim, TextAnchor.MiddleCenter);
            for (int i = s_page * rows; i < Mathf.Min(list.Count, (s_page + 1) * rows); i++)
            {
                Registro r = list[i];
                bool mine = string.Equals(r.nome, Config.Current.nickname, System.StringComparison.OrdinalIgnoreCase);
                Ui.Fill(new Rect(x, y, w, 48f), mine ? new Color(0.93f, 0.66f, 0.24f, 0.16f) : new Color(1f, 1f, 1f, 0.035f), 5f);
                Ui.Fill(new Rect(x, y, 5f, 48f), Dados.Cor[r.classe], 2f);
                Color place = i == 0 ? new Color(1f, 0.8f, 0.3f) : i == 1 ? new Color(0.82f, 0.86f, 0.92f) : i == 2 ? new Color(0.85f, 0.55f, 0.32f) : Ui.Dim;
                string[] cells = { $"{i + 1}º", r.nome, Pontuacao.Escreve(r.pontos), r.FoiAte, r.Estilo, r.Tempo, r.data.Length >= 5 ? r.data.Substring(0, 5) : r.data };
                for (int k = 0; k < 7; k++) Ui.Text(new Rect(x + 16f + w * cols[k], y, w * ((k < 6 ? cols[k + 1] : 1f) - cols[k]), 48f), cells[k], k == 2 ? 23f : 19f, k == 0 ? place : k == 2 ? Ui.Accent : k == 1 ? Color.white : Ui.Dim, TextAnchor.MiddleLeft, k < 3);
                y += 53f;
            }
            Pages(x, w, pages);
        }

        /// <summary>Uma linha por pessoa, somando todas as runs de todas as versões.</summary>
        static void Players(float x, float y, float w)
        {
            List<Placar> list = Ranking.Jogadores();
            float[] cols = { 0f, 0.055f, 0.255f, 0.4f, 0.55f, 0.63f, 0.73f, 0.84f };
            string[] heads = { "", "Jogador", "Melhor run", "Pontos somados", "Runs", "Vitórias", "Abates", "Tempo de jogo" };
            for (int i = 0; i < 8; i++) Ui.Text(new Rect(x + 16f + w * cols[i], y, 300f, 32f), heads[i], 18f, Ui.Dim);
            y += 38f;
            const int rows = 12;
            int pages = Mathf.Max(1, (list.Count + rows - 1) / rows);
            s_page = Mathf.Clamp(s_page, 0, pages - 1);
            if (list.Count == 0) Ui.Text(new Rect(x, 380f, w, 90f), "Ninguém por aqui ainda.\nTermine uma run e o seu nome aparece nesta lista.", 24f, Ui.Dim, TextAnchor.MiddleCenter);
            for (int i = s_page * rows; i < Mathf.Min(list.Count, (s_page + 1) * rows); i++)
            {
                Placar p = list[i];
                bool mine = string.Equals(p.Nome, Config.Current.nickname, System.StringComparison.OrdinalIgnoreCase);
                Ui.Fill(new Rect(x, y, w, 48f), mine ? new Color(0.93f, 0.66f, 0.24f, 0.16f) : new Color(1f, 1f, 1f, 0.035f), 5f);
                Ui.Fill(new Rect(x, y, 5f, 48f), Dados.Cor[p.Classe], 2f);
                Color place = i == 0 ? new Color(1f, 0.8f, 0.3f) : i == 1 ? new Color(0.82f, 0.86f, 0.92f) : i == 2 ? new Color(0.85f, 0.55f, 0.32f) : Ui.Dim;
                string[] cells = { $"{i + 1}º", p.Nome, Pontuacao.Escreve(p.Melhor), p.Total.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", "."), p.Runs.ToString(), p.Vitorias.ToString(), Pontuacao.Escreve(p.Abates), p.Horas };
                for (int k = 0; k < 8; k++) Ui.Text(new Rect(x + 16f + w * cols[k], y, w * ((k < 7 ? cols[k + 1] : 1f) - cols[k]), 48f), cells[k], k == 2 ? 23f : 19f, k == 0 ? place : k == 2 ? Ui.Accent : k == 1 ? Color.white : Ui.Dim, TextAnchor.MiddleLeft, k < 3);
                y += 53f;
            }
            Pages(x, w, pages);
        }

        static void Pages(float x, float w, int pages)
        {
            if (Ui.Button(new Rect(x, 870f, 300f, 62f), "Voltar", true)) { s_screen = Tela.Nada; if (InGame) Recapture(); }
            Ui.Text(new Rect(x + 320f, 870f, w - 720f, 62f), "Os recordes passam de uma versão para a outra, e quem joga na mesma sala troca os seus.", 18f, Ui.Dim);
            if (pages < 2) return;
            if (Ui.Button(new Rect(x + w - 330f, 870f, 90f, 62f), "<")) s_page--;
            Ui.Text(new Rect(x + w - 236f, 870f, 140f, 62f), $"{s_page + 1} de {pages}", 20f, Color.white, TextAnchor.MiddleCenter);
            if (Ui.Button(new Rect(x + w - 90f, 870f, 90f, 62f), ">")) s_page++;
        }

        static void Card(Rect r, Carta c, int number, bool hover, float appear)
        {
            r.y += (1f - appear) * 60f - (hover ? 12f : 0f);
            Color back = Color.Lerp(new Color(0.05f, 0.05f, 0.075f, 0.97f * appear), new Color(c.Cor.r, c.Cor.g, c.Cor.b, 0.97f * appear), hover ? 0.22f : 0.07f);
            Ui.Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(c.Cor.r, c.Cor.g, c.Cor.b, (hover ? 1f : 0.45f) * appear), 15f);
            Ui.Fill(r, back, 12f);
            Ui.Fill(new Rect(r.x, r.y, r.width, 56f), new Color(c.Cor.r, c.Cor.g, c.Cor.b, 0.28f * appear), 12f);
            Color white = new Color(1f, 1f, 1f, appear);
            Ui.Text(new Rect(r.x, r.y, r.width, 56f), c.Selo, 19f, white, TextAnchor.MiddleCenter, true);
            Ui.Text(new Rect(r.x + 16f, r.y + 84f, r.width - 32f, 84f), c.Titulo, 36f, Color.Lerp(new Color(c.Cor.r, c.Cor.g, c.Cor.b, appear), white, 0.35f), TextAnchor.MiddleCenter, true);
            Ui.Text(new Rect(r.x + 24f, r.y + 176f, r.width - 48f, 140f), c.Texto, 23f, white, TextAnchor.UpperCenter);
            Ui.Text(new Rect(r.x, r.yMax - 52f, r.width, 40f), number.ToString(), 26f, new Color(1f, 1f, 1f, 0.5f * appear), TextAnchor.MiddleCenter, true);
        }

        static float CardWidth(int n, float gap) => Mathf.Min(360f, (Ui.W - 80f - gap * (n - 1)) / n);

        int Cards(string title, Carta[] cards)
        {
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), new Color(0.01f, 0.01f, 0.03f, 0.55f));
            Ui.Text(new Rect(0f, 150f, Ui.W, 60f), title, 44f, Color.white, TextAnchor.MiddleCenter, true, true);
            int n = cards.Length;
            float h = 390f, gap = n > 3 ? 24f : 34f, w = CardWidth(n, gap), x = Ui.W * 0.5f - (w * n + gap * (n - 1)) * 0.5f, y = 280f;
            int picked = -1;
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x + i * (w + gap), y, w, h);
                bool active = !s_pause && s_screen == Tela.Nada, focus = active && Ui.Foco(r);
                bool hover = active && !Entrada.NoControle && Ui.Px(r).Contains(Event.current.mousePosition) || focus;
                Card(r, cards[i], i + 1, hover, Mathf.Clamp01((Time.unscaledTime - _deal - i * 0.09f) * 5f));
                if (active && (GUI.Button(Ui.Px(r), GUIContent.none, GUIStyle.none) || Ui.Apertou(focus))) picked = i;
            }
            return picked;
        }

        void Reward()
        {
            if (_dealt != Match.MinhaOferta) { _dealt = Match.MinhaOferta; _deal = Time.unscaledTime; }
            Jogador me = Jogador.Local;
            Carta[] cards = System.Array.ConvertAll(Match.MinhaOferta, m => Dados.Descrever(m, me.Classe, me.Ficha));
            bool relics = Dados.EhReliquia(Match.MinhaOferta[0]);
            int pick = Cards(relics ? "Escolha uma relíquia" : me.Ficha.Path < 0 ? "Escolha seu caminho" : "Sala limpa! Escolha uma melhoria", cards);
            Waiting("Falta escolher", Jogador.Todos.FindAll(p => p.Escolhendo.Value));
            if (pick >= 0) Choose(pick);
        }

        static void Waiting(string title, List<Jogador> who, float y = 720f)
        {
            if (Jogador.Todos.Count < 2) return;
            Ui.Text(new Rect(0f, y, Ui.W, 34f), title + ": " + string.Join(", ", who.ConvertAll(p => p.IsOwner ? "você" : p.Nome)), 23f, Ui.Dim, TextAnchor.MiddleCenter, false, true);
        }

        void Vote()
        {
            if (_dealt != null) { _dealt = null; _deal = Time.unscaledTime; }
            int n = Match.Decidindo ? 2 : 3;
            var cards = new Carta[n];
            if (Match.Decidindo)
            {
                cards[0] = new Carta { Titulo = "Fechar a Fenda", Texto = "Acaba aqui, com vitória. Os pontos ficam guardados.", Selo = "VITÓRIA", Cor = new Color(1f, 0.78f, 0.3f) };
                cards[1] = new Carta { Titulo = "Ir mais fundo", Texto = "Os três mundos de novo, e a Fenda sabe do que vocês são capazes. Vocês ficam com tudo que têm.", Selo = $"FUNDO {Match.Fundo.Value + 1}", Cor = new Color(0.75f, 0.3f, 1f) };
            }
            else for (int i = 0; i < 3; i++) cards[i] = Dados.Descrever(Match.Bencoes[i]);
            bool done = Match.Escolhida >= 0;
            int pick = Cards(done ? "O grupo escolheu: " + cards[Match.Escolhida].Titulo : Match.Decidindo ? "O Escorpião caiu. E agora?" : "Votem numa bênção para o grupo", cards);
            float gap = 34f, w = CardWidth(n, gap), x = Ui.W * 0.5f - (w * n + gap * (n - 1)) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                bool mine = Match.MeuVoto == i, won = Match.Escolhida == i;
                string text = won ? "ESCOLHIDA" : Match.Votos[i] == 1 ? "1 voto" : $"{Match.Votos[i]} votos";
                Ui.Text(new Rect(x + i * (w + gap), 684f, w, 40f), text + (mine && !won ? "  (seu)" : ""), 25f, won ? Ui.Good : mine ? Ui.Accent : Ui.Dim, TextAnchor.MiddleCenter, true, true);
            }
            Ui.Text(new Rect(0f, 740f, Ui.W, 34f), Match.Decidindo ? "Empate fecha a Fenda." : "Empate vai no sorteio.", 20f, Ui.Dim, TextAnchor.MiddleCenter, false, true);
            if (pick >= 0 && !done) Choose(pick);
        }

        void End()
        {
            bool won = Match.Vitoria.Value;
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), won ? new Color(0.05f, 0.02f, 0.1f, 0.8f) : new Color(0.09f, 0.01f, 0.01f, 0.82f));
            Ui.Text(new Rect(0f, 90f, Ui.W, 110f), won ? "VITÓRIA" : "DERROTA", 96f, won ? new Color(1f, 0.8f, 0.35f) : Ui.Bad, TextAnchor.MiddleCenter, true, true);
            string phrase = won ? "A Fenda fechou. Por enquanto." : Mundo.Qual == 3 ? "O Deserto engoliu mais uma turma." : Mundo.Qual == 2 ? "A Cidade das Máquinas ficou com vocês de enfeite." : "O Castelo ganhou esqueletos novos.";
            int time = Mathf.RoundToInt(Match.Tempo.Value);
            Ui.Text(new Rect(0f, 200f, Ui.W, 40f), $"{phrase}   Tempo: {time / 60}:{time % 60:00}   {Perigos.Nome[Match.Perigo.Value]}{(Match.Fundo.Value > 0 ? $"   Fundo {Match.Fundo.Value}" : "")}", 25f, Color.white, TextAnchor.MiddleCenter, false, true);
            // O seu resultado e onde ele ficou no ranking.
            Registro run = Match.Meu;
            float w = 1320f, x = (Ui.W - w) * 0.5f, y = 330f;
            if (run != null)
            {
                int before = Ranking.Melhor(run.nome, run.id), place = Ranking.Posicao(run.id);
                bool record = place > 0 && run.pontos > before;
                string line = place <= 0 ? "Run com menu de testes não entra no ranking." : record ? $"NOVO RECORDE!   {place}º no ranking" : $"{place}º no ranking   ·   seu recorde é {Pontuacao.Escreve(before)}";
                Ui.Text(new Rect(0f, 240f, Ui.W, 44f), $"{Pontuacao.Escreve(run.pontos)} pontos", 38f, Ui.Accent, TextAnchor.MiddleCenter, true, true);
                Ui.Text(new Rect(0f, 284f, Ui.W, 34f), line, 24f, record ? Color.Lerp(new Color(1f, 0.8f, 0.3f), Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)) : Ui.Dim, TextAnchor.MiddleCenter, record, true);
            }
            float[] cols = { 24f, 340f, 530f, 790f, 920f, 1100f };
            string[] heads = { "Jogador", "Classe", "Caminho", "Abates", "Dano", "Pontos" };
            for (int i = 0; i < 6; i++) Ui.Text(new Rect(x + cols[i], y, 280f, 34f), heads[i], 20f, Ui.Dim);
            y += 42f;
            var order = new List<Jogador>(Jogador.Todos);
            order.Sort((a, b) => b.Pontos.Value.CompareTo(a.Pontos.Value));
            foreach (Jogador p in order)
            {
                Ficha f = p.Ficha;
                Ui.Fill(new Rect(x, y, w, 72f), Ui.Panel, 8f);
                Ui.Fill(new Rect(x, y, 6f, 72f), p.Cor, 3f);
                bool known = p.Classe != Classe.Nenhuma;
                string[] cells = { order.Count > 1 ? $"{order.IndexOf(p) + 1}º  {p.Nome}" : p.Nome, known ? Dados.Nome[(int)p.Classe] : "-", known && f.Path >= 0 ? $"{Dados.Caminho[(int)p.Classe, f.Path]} {f.Level}" : "-", p.Abates.Value.ToString(), Pontuacao.Escreve(Mathf.RoundToInt(p.DanoTotal.Value)), Pontuacao.Escreve(p.Pontos.Value) };
                for (int i = 0; i < 6; i++) Ui.Text(new Rect(x + cols[i], y, i == 0 ? 300f : 290f, 72f), cells[i], 26f, i == 1 ? p.Cor : i == 5 ? Ui.Accent : Color.white, TextAnchor.MiddleLeft, i is 0 or 5);
                y += 82f;
            }
            y = Mathf.Max(y + 30f, 760f);
            if (Match.IsServer) { if (Ui.Button(new Rect(Ui.W * 0.5f - 330f, y, 320f, 72f), "Outra run", true, false, 28f)) Match.ServerNovaRun(); }
            else Ui.Text(new Rect(Ui.W * 0.5f - 420f, y, 400f, 72f), "O host começa a próxima run.", 21f, Ui.Dim, TextAnchor.MiddleRight);
            if (Ui.Button(new Rect(Ui.W * 0.5f + 10f, y, 320f, 72f), "Sair para o menu")) Sessao.Atual.Leave();
        }

        void Pause()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), new Color(0.01f, 0.01f, 0.03f, 0.6f));
            float x = Ui.W * 0.5f - 200f, y = 320f;
            Ui.Text(new Rect(0f, 220f, Ui.W, 60f), "PAUSA (o jogo continua)", 38f, Color.white, TextAnchor.MiddleCenter, true, true);
            if (Ui.Button(new Rect(x, y, 400f, 64f), "Voltar ao jogo", true)) { s_pause = false; Recapture(); }
            if (Ui.Button(new Rect(x, y + 78f, 400f, 60f), "Opções")) s_screen = Tela.Opcoes;
            if (Ui.Button(new Rect(x, y + 152f, 400f, 60f), "Ranking")) s_screen = Tela.Ranking;
            if (Ui.Button(new Rect(x, y + 226f, 400f, 60f), "Conquistas")) s_screen = Tela.Conquistas;
            if (Match.Correndo && Ui.Button(new Rect(x + 416f, y, 230f, 64f), "Fiquei preso", false, false, 20f)) { Jogador.Local.DestravarRpc(); s_pause = false; Recapture(); }
            if (Ui.Button(new Rect(x, y + 300f, 400f, 60f), Match.IsServer ? "Encerrar a sala" : "Sair da sala")) { Match.Desistir(); Sessao.Atual.Leave(); return; }
            if (Ui.Button(new Rect(x, y + 374f, 400f, 60f), "Fechar o jogo")) { Match.Desistir(); Application.Quit(); }
            Ficha f = Jogador.Local.Ficha;
            float ry = 320f;
            for (Melhoria m = Melhoria.Brasa; Match.Correndo && m < Melhoria.Total; m++)
            {
                if (!f.Tem(m)) continue;
                Carta c = Dados.Descrever(m, Jogador.Local.Classe, f);
                Ui.Fill(new Rect(40f, ry, 480f, 62f), Ui.Panel, 6f);
                Ui.Fill(new Rect(40f, ry, 5f, 62f), c.Cor, 2f);
                Ui.Text(new Rect(58f, ry + 3f, 450f, 24f), c.Titulo, 19f, c.Cor, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(58f, ry + 25f, 455f, 36f), c.Texto, 15f, Ui.Dim, TextAnchor.UpperLeft);
                ry += 67f;
            }
            if (Match.Correndo) Ui.Text(new Rect(0f, y + 450f, Ui.W, 34f), "Sair agora guarda os seus pontos no ranking.", 20f, Ui.Dim, TextAnchor.MiddleCenter, false, true);
        }

        void Options()
        {
            Config c = Config.Current;
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), new Color(0.01f, 0.01f, 0.03f, 0.5f));
            float w = 960f, x = (Ui.W - w) * 0.5f, y = 150f;
            Ui.Fill(new Rect(x - 30f, 60f, w + 60f, 900f), Ui.Panel, 12f);
            Ui.Text(new Rect(x, 76f, 200f, 56f), "Opções", 38f, Color.white, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < Abas.Length; i++) if (Ui.Button(new Rect(x + w - Abas.Length * 172f + i * 172f, 80f, 164f, 48f), Abas[i], false, s_options == i, 20f)) { s_options = i; s_binding = -1; }
            GUI.changed = false;
            Rect Row() { var r = new Rect(x, y, w, 58f); y += 64f; return r; }
            string Percent(float v) => Mathf.RoundToInt(v * 100f) + "%";
            int quality = c.quality;
            bool full = c.fullscreen;
            switch (s_options)
            {
                case 0:
                    c.sensitivity = Ui.Slider(Row(), "Sensibilidade do mouse", c.sensitivity, 0.1f, 4f, c.sensitivity.ToString("0.00"));
                    c.padSpeed = Ui.Slider(Row(), "Velocidade da mira no controle", c.padSpeed, 0.2f, 2.5f, c.padSpeed.ToString("0.00"));
                    c.invertY = Ui.Toggle(Row(), "Inverter eixo vertical", c.invertY);
                    c.fov = Mathf.Round(Ui.Slider(Row(), "Campo de visão", c.fov, 75f, 115f, Mathf.RoundToInt(c.fov) + "°"));
                    c.shake = Ui.Slider(Row(), "Tremor da câmera", c.shake, 0f, 1f, Percent(c.shake));
                    if (Ui.Button(new Rect(x, y + 10f, 430f, 54f), c.hints == 0 ? "As dicas vão aparecer de novo" : "Mostrar as dicas de novo", false, false, 21f, c.hints != 0)) { c.hints = 0; _dirty = true; }
                    break;
                case 1:
                    c.master = Ui.Slider(Row(), "Volume geral", c.master, 0f, 1f, Percent(c.master));
                    c.music = Ui.Slider(Row(), "Música", c.music, 0f, 1f, Percent(c.music));
                    c.effects = Ui.Slider(Row(), "Efeitos", c.effects, 0f, 1f, Percent(c.effects));
                    break;
                case 2:
                    quality = Ui.Choice(Row(), "Qualidade gráfica", c.quality, Config.Qualities);
                    c.comic = Ui.Toggle(Row(), "Visual de quadrinhos", c.comic, "Contorno, retícula e onomatopeias. Desligado, fica como antes.");
                    full = Ui.Toggle(Row(), "Tela cheia", c.fullscreen);
                    c.showFps = Ui.Toggle(Row(), "Mostrar FPS", c.showFps);
                    break;
                default:
                    for (int i = 0; i < (int)Acao.Total; i++)
                    {
                        var r = new Rect(x + i % 2 * (w * 0.5f + 8f), y + i / 2 * 66f, w * 0.5f - 8f, 58f);
                        Ui.Fill(r, new Color(1f, 1f, 1f, 0.03f), 4f);
                        Ui.Text(new Rect(r.x + 16f, r.y, r.width - 190f, r.height), Entrada.Nomes[i], 19f, Color.white);
                        if (Ui.Button(new Rect(r.xMax - 168f, r.y + 6f, 160f, 46f), s_binding == i ? "aperte..." : Entrada.Escrita((Acao)i), s_binding == i, false, 21f)) s_binding = i;
                    }
                    y += 6 * 66f;
                    if (Ui.Button(new Rect(x + w * 0.5f + 8f, y - 60f, w * 0.5f - 8f, 46f), "Voltar às teclas de fábrica", false, false, 19f)) Entrada.Restaurar();
                    Ui.Text(new Rect(x, y + 14f, w, 150f), "Atirar e mirar ficam nos botões do mouse. Esc cancela a troca.\n\nControle: A pula, B esquiva, RS desliza, X recarrega, LB habilidade, RB segunda habilidade, Y usa, RT atira, LT mira ou bloqueia.", 19f, Ui.Dim, TextAnchor.UpperLeft);
                    break;
            }
            bool window = full != c.fullscreen;
            c.fullscreen = full;
            if (quality != c.quality) { c.quality = quality; GUI.changed = true; }
            if (GUI.changed)
            {
                c.Apply();
                if (window) c.ApplyWindow();
                if (InGame) c.ApplyTo(Jogador.Local.Cam); else c.ApplyTo(_camera);
                _dirty = true;
            }
            if (Ui.Button(new Rect(x, 870f, 300f, 62f), "Pronto", true)) { s_binding = -1; s_screen = Tela.Nada; if (_dirty) c.Save(); _dirty = false; if (InGame) Recapture(); }
            if (Ui.Button(new Rect(x + 320f, 870f, 240f, 62f), "Créditos")) s_screen = Tela.Creditos;
        }
        bool _dirty;
        static readonly string[] Abas = { "Jogo", "Som", "Vídeo", "Controles" };

        static void Credits()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), new Color(0.01f, 0.01f, 0.03f, 0.5f));
            float w = 1080f, x = (Ui.W - w) * 0.5f;
            Ui.Fill(new Rect(x - 30f, 60f, w + 60f, 900f), Ui.Panel, 12f);
            Ui.Text(new Rect(x, 76f, w, 56f), "Créditos", 38f, Color.white, TextAnchor.MiddleLeft, true);
            TextAsset text = Resources.Load<TextAsset>("creditos");
            Ui.Text(new Rect(x, 150f, w, 700f), text != null ? text.text : "", 21f, Color.white, TextAnchor.UpperLeft);
            if (Ui.Button(new Rect(x, 870f, 300f, 62f), "Voltar", true)) s_screen = Tela.Nada;
        }

        // ---------- debug (F1, só o host) ----------

        void Cheats()
        {
            float x = 40f, y = 40f, w = 560f;
            Ui.Fill(new Rect(x - 14f, y - 14f, w + 28f, 760f), Ui.Panel, 10f);
            Ui.Text(new Rect(x, y, w, 40f), "DEBUG (F1 fecha)", 25f, Ui.Accent, TextAnchor.MiddleLeft, true);
            y += 52f;
            Jogador me = Jogador.Local;
            for (int i = 0; i < 4; i++)
                if (Ui.Button(new Rect(x + i * 141f, y, 135f, 48f), Dados.Nome[i], false, me.Classe == (Classe)i, 19f)) { Match.DeTeste.Value = true; me.ServerPrepare((Classe)i); }
            y += 60f;
            if (Ui.Button(new Rect(x, y, 180f, 48f), "Pular sala", false, false, 19f)) Match.DebugPular();
            for (int i = 1; i <= Mundo.Mundos; i++) if (Ui.Button(new Rect(x + 62f + i * 126f, y, 120f, 48f), Mundo.DonoDoLugar(i), false, false, 18f)) Match.DebugIr(i, Mundo.SalasPorMundo);
            y += 60f;
            if (Ui.Button(new Rect(x, y, 276f, 48f), "Matar todos os inimigos", false, false, 19f)) Match.DebugMatar();
            if (Ui.Button(new Rect(x + 284f, y, 276f, 48f), me.Imortal ? "Invencível: sim" : "Invencível: não", false, me.Imortal, 19f)) { Match.DeTeste.Value = true; foreach (Jogador p in Jogador.Todos) p.Imortal = !p.Imortal; }
            y += 66f;
            if (me.Classe == Classe.Nenhuma) { Ui.Text(new Rect(x, y, w, 40f), "Escolha uma classe para dar melhorias.", 19f, Ui.Dim); return; }
            Ui.Text(new Rect(x, y, w, 30f), "Dar melhoria", 20f, Ui.Dim);
            y += 34f;
            for (int i = 0; i < Dados.Caminhos; i++)
                if (Ui.Button(new Rect(x + i * 141f, y, 137f, 48f), Dados.Caminho[(int)me.Classe, i] + (me.Ficha.Path == i ? " " + me.Ficha.Level : ""), false, me.Ficha.Path == i, 15f))
                {
                    Match.DeTeste.Value = true;
                    if (me.Ficha.Path >= 0 && me.Ficha.Path != i) { Classe same = me.Classe; me.ServerPrepare(same); }
                    if (me.Ficha.Level < 4) Match.ServerDar(me, Dados.CartaDoCaminho(i));
                }
            y += 56f;
            int k = 0;
            Ui.Fill(new Rect(x + w + 26f, 26f, w + 28f, 760f), Ui.Panel, 10f);
            Ui.Text(new Rect(x + w + 40f, 40f, w, 40f), "Relíquias e cacos", 25f, Ui.Accent, TextAnchor.MiddleLeft, true);
            if (Ui.Button(new Rect(x + w + 40f, 92f, 276f, 46f), "+100 cacos", false, false, 18f)) { Match.DeTeste.Value = true; me.ServerCacos(100); }
            for (int i = (int)Melhoria.ForcaDoCaminho; i < (int)Melhoria.Total; i++)
            {
                if ((Melhoria)i == Melhoria.ArmaNova) continue;
                if (Dados.EhReliquia((Melhoria)i))
                {
                    int j = i - (int)Melhoria.Brasa;
                    bool has = me.Ficha.Tem((Melhoria)i);
                    if (Ui.Button(new Rect(x + w + 40f + j % 3 * 188f, 152f + j / 3 * 52f, 184f, 46f), Dados.NomeDaReliquia((Melhoria)i), false, has, 16f) && !has) { Match.DeTeste.Value = true; Match.ServerDar(me, (Melhoria)i); }
                    continue;
                }
                if (Ui.Button(new Rect(x + k % 3 * 188f, y + k / 3 * 52f, 184f, 46f), Dados.Descrever((Melhoria)i, me.Classe, me.Ficha).Titulo, false, false, 17f)) { Match.DeTeste.Value = true; Match.ServerDar(me, (Melhoria)i); }
                k++;
            }
        }
    }
}
