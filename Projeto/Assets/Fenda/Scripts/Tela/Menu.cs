using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fenda
{
    /// <summary>Menu inicial, sala de espera, pausa, opções, recompensa, votação, tela final e debug.</summary>
    public sealed class Menu : MonoBehaviour
    {
        enum Tela { Nada, Entrar, Opcoes, Creditos, Debug, Ranking }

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
                return phase == Fase.Fim || phase == Fase.Votacao || phase == Fase.Recompensa && Jogador.Local.Escolhendo.Value;
            }
        }

        public static void OnPlayerSpawned()
        {
            s_pause = false;
            s_screen = Tela.Nada;
            if (s_me != null && s_me._camera != null) s_me._camera.gameObject.SetActive(false);
            Recapture();
        }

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
            if (Config.Argument("-telas") != null) StartCoroutine(Fotografar(Config.Argument("-telas")));
            Testes.Comecar(this);
        }
        static bool s_window;

        /// <summary>Teste: fotografa cada tela do menu e fecha.</summary>
        System.Collections.IEnumerator Fotografar(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            foreach (Tela screen in new[] { Tela.Nada, Tela.Entrar, Tela.Opcoes, Tela.Creditos, Tela.Ranking })
            {
                s_screen = screen;
                yield return new WaitForSeconds(1.5f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, $"tela_{(int)screen}.png"));
                yield return new WaitForSeconds(0.4f);
            }
            Application.Quit();
        }

        void Update()
        {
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

            Keyboard keys = Keyboard.current;
            if (keys == null || Piloto.On) return;
            if (InGame)
            {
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
            _ambience.volume = Mathf.MoveTowards(_ambience.volume, 0.3f, Time.unscaledDeltaTime * 0.2f);
        }

        void Music()
        {
            bool fight = InGame && Match.Fase.Value == Fase.Luta && Mundo.Qual > 0;
            if (fight && (!_music.isPlaying || _music.volume < 0.01f))
            {
                AudioClip clip = ProceduralAudio.Music(Mundo.Qual);
                if (_music.clip != clip || !_music.isPlaying) { _music.clip = clip; _music.Play(); }
            }
            _music.volume = Mathf.MoveTowards(_music.volume, fight ? 0.26f : 0f, Time.unscaledDeltaTime * 0.25f);
            if (!fight && _music.volume <= 0f && _music.isPlaying) _music.Stop();
        }

        static void Choose(int card)
        {
            if (Match.Fase.Value == Fase.Recompensa && Jogador.Local.Escolhendo.Value) { if (Match.MinhaOferta == null || card >= Match.MinhaOferta.Length) return; Sfx.Flat(ProceduralAudio.Pick(), 0.6f); Jogador.Local.EscolherRpc(card); }
            else if (Match.Fase.Value == Fase.Votacao && Match.Escolhida < 0 && card < 3) { Match.MeuVoto = card; Sfx.Flat(ProceduralAudio.Pick(), 0.5f); Jogador.Local.VotarRpc(card); }
        }

        // ---------- desenho ----------

        void OnGUI()
        {
            if (Testes.SemTela) return;
            if (!InGame) { MainMenu(); return; }
            Hud.Draw();
            Fase phase = Match.Fase.Value;
            if (phase == Fase.Lobby) Lobby();
            if (phase == Fase.Recompensa && Jogador.Local.Escolhendo.Value && Match.MinhaOferta != null) Reward();
            if (phase == Fase.Votacao && Match.Bencoes != null) Vote();
            if (phase == Fase.Fim) End();
            if (Config.Current.showFps) Ui.Text(new Rect(Ui.W - 130f, Ui.H - 30f, 120f, 26f), $"{_fps:0} fps", 17f, Ui.Dim, TextAnchor.MiddleRight, false, true);
            if (s_screen == Tela.Opcoes) Options();
            else if (s_screen == Tela.Creditos) Credits();
            else if (s_screen == Tela.Ranking) Scores();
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
                if (Ui.Button(new Rect(122f, y + 78f, 458f, 60f), "Entrar por IP")) s_screen = Tela.Entrar;
                if (Ui.Button(new Rect(122f, y + 150f, 458f, 60f), "Ranking")) s_screen = Tela.Ranking;
                if (Ui.Button(new Rect(122f, y + 222f, 458f, 60f), "Opções")) s_screen = Tela.Opcoes;
                if (Ui.Button(new Rect(122f, y + 294f, 458f, 60f), "Créditos")) s_screen = Tela.Creditos;
                if (Ui.Button(new Rect(122f, y + 366f, 458f, 60f), "Sair")) Application.Quit();
                y += 444f;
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
            Podio();
            bool mine = Jogador.Local.Pronto.Value;
            Ui.Text(new Rect(0f, Ui.H - 170f, Ui.W, 50f), mine ? "Você está pronto. F para desmarcar." : "Aperte F quando estiver pronto", 34f, mine ? Ui.Good : Color.white, TextAnchor.MiddleCenter, true, true);
            Ui.Text(new Rect(0f, Ui.H - 122f, Ui.W, 32f), "WASD andar   Espaço pular   Shift esquivar   Esc menu", 20f, Ui.Dim, TextAnchor.MiddleCenter, false, true);
        }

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
                Ui.Text(new Rect(x + 52f, at + 23f, 360f, 22f), $"{best[i].FoiAte}  ·  {best[i].Estilo}", 15f, Ui.Dim);
            }
        }

        static int s_tab, s_page;

        static void Scores()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), new Color(0.01f, 0.01f, 0.03f, 0.5f));
            float w = Mathf.Min(1360f, Ui.W - 100f), x = (Ui.W - w) * 0.5f, y = 150f;
            Ui.Fill(new Rect(x - 30f, 60f, w + 60f, 900f), Ui.Panel, 12f);
            Ui.Text(new Rect(x, 76f, 400f, 56f), "Ranking", 38f, Color.white, TextAnchor.MiddleLeft, true);
            string[] tabs = { "Geral", "Sozinho", "Em grupo" };
            for (int i = 0; i < 3; i++) if (Ui.Button(new Rect(x + w - 540f + i * 182f, 80f, 176f, 48f), tabs[i], false, s_tab == i, 20f)) { s_tab = i; s_page = 0; }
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
            if (Ui.Button(new Rect(x, 870f, 300f, 62f), "Voltar", true)) { s_screen = Tela.Nada; if (InGame) Recapture(); }
            Ui.Text(new Rect(x + 320f, 870f, w - 720f, 62f), "Quem joga na mesma sala troca os recordes.", 18f, Ui.Dim);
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
                bool hover = Ui.Px(r).Contains(Event.current.mousePosition) && !s_pause;
                Card(r, cards[i], i + 1, hover, Mathf.Clamp01((Time.unscaledTime - _deal - i * 0.09f) * 5f));
                if (!s_pause && s_screen == Tela.Nada && GUI.Button(Ui.Px(r), GUIContent.none, GUIStyle.none)) picked = i;
            }
            return picked;
        }

        void Reward()
        {
            if (_dealt != Match.MinhaOferta) { _dealt = Match.MinhaOferta; _deal = Time.unscaledTime; }
            Jogador me = Jogador.Local;
            Carta[] cards = System.Array.ConvertAll(Match.MinhaOferta, m => Dados.Descrever(m, me.Classe, me.Ficha));
            int pick = Cards(me.Ficha.Path < 0 ? "Escolha seu caminho" : "Sala limpa! Escolha uma melhoria", cards);
            Waiting("Falta escolher", Jogador.Todos.FindAll(p => p.Escolhendo.Value));
            if (pick >= 0) Choose(pick);
        }

        static void Waiting(string title, List<Jogador> who)
        {
            if (Jogador.Todos.Count < 2) return;
            Ui.Text(new Rect(0f, 720f, Ui.W, 34f), title + ": " + string.Join(", ", who.ConvertAll(p => p.IsOwner ? "você" : p.Nome)), 23f, Ui.Dim, TextAnchor.MiddleCenter, false, true);
        }

        void Vote()
        {
            if (_dealt != null) { _dealt = null; _deal = Time.unscaledTime; }
            var cards = new Carta[3];
            for (int i = 0; i < 3; i++) cards[i] = Dados.Descrever(Match.Bencoes[i]);
            bool done = Match.Escolhida >= 0;
            int pick = Cards(done ? "O grupo escolheu: " + cards[Match.Escolhida].Titulo : "Votem numa bênção para o grupo", cards);
            float gap = 34f, w = CardWidth(3, gap), x = Ui.W * 0.5f - (w * 3f + gap * 2f) * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                bool mine = Match.MeuVoto == i, won = Match.Escolhida == i;
                string text = won ? "ESCOLHIDA" : Match.Votos[i] == 1 ? "1 voto" : $"{Match.Votos[i]} votos";
                Ui.Text(new Rect(x + i * (w + gap), 684f, w, 40f), text + (mine && !won ? "  (seu)" : ""), 25f, won ? Ui.Good : mine ? Ui.Accent : Ui.Dim, TextAnchor.MiddleCenter, true, true);
            }
            Ui.Text(new Rect(0f, 740f, Ui.W, 34f), "Empate vai no sorteio.", 20f, Ui.Dim, TextAnchor.MiddleCenter, false, true);
            if (pick >= 0 && !done) Choose(pick);
        }

        void End()
        {
            bool won = Match.Vitoria.Value;
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), won ? new Color(0.05f, 0.02f, 0.1f, 0.8f) : new Color(0.09f, 0.01f, 0.01f, 0.82f));
            Ui.Text(new Rect(0f, 90f, Ui.W, 110f), won ? "VITÓRIA" : "DERROTA", 96f, won ? new Color(1f, 0.8f, 0.35f) : Ui.Bad, TextAnchor.MiddleCenter, true, true);
            string phrase = won ? "A Fenda fechou. Por enquanto." : Mundo.Qual == 2 ? "A Cidade das Máquinas ficou com vocês de enfeite." : "O Castelo ganhou esqueletos novos.";
            int time = Mathf.RoundToInt(Match.Tempo.Value);
            Ui.Text(new Rect(0f, 200f, Ui.W, 40f), $"{phrase}   Tempo: {time / 60}:{time % 60:00}", 25f, Color.white, TextAnchor.MiddleCenter, false, true);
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
            if (Ui.Button(new Rect(x, y + 226f, 400f, 60f), Match.IsServer ? "Encerrar a sala" : "Sair da sala")) { Match.Desistir(); Sessao.Atual.Leave(); return; }
            if (Ui.Button(new Rect(x, y + 300f, 400f, 60f), "Fechar o jogo")) { Match.Desistir(); Application.Quit(); }
            if (Match.Correndo) Ui.Text(new Rect(0f, y + 376f, Ui.W, 34f), "Sair agora guarda os seus pontos no ranking.", 20f, Ui.Dim, TextAnchor.MiddleCenter, false, true);
        }

        void Options()
        {
            Config c = Config.Current;
            Ui.Fill(new Rect(0f, 0f, Ui.W, Ui.H), new Color(0.01f, 0.01f, 0.03f, 0.5f));
            float w = 960f, x = (Ui.W - w) * 0.5f, y = 150f;
            Ui.Fill(new Rect(x - 30f, 60f, w + 60f, 900f), Ui.Panel, 12f);
            Ui.Text(new Rect(x, 76f, w, 56f), "Opções", 38f, Color.white, TextAnchor.MiddleLeft, true);
            GUI.changed = false;
            Rect Row() { var r = new Rect(x, y, w, 58f); y += 64f; return r; }
            c.sensitivity = Ui.Slider(Row(), "Sensibilidade do mouse", c.sensitivity, 0.1f, 4f, c.sensitivity.ToString("0.00"));
            c.invertY = Ui.Toggle(Row(), "Inverter eixo vertical", c.invertY);
            c.master = Ui.Slider(Row(), "Volume", c.master, 0f, 1f, Mathf.RoundToInt(c.master * 100f) + "%");
            int quality = Ui.Choice(Row(), "Qualidade gráfica", c.quality, Config.Qualities);
            c.fov = Mathf.Round(Ui.Slider(Row(), "Campo de visão", c.fov, 75f, 115f, Mathf.RoundToInt(c.fov) + "°"));
            c.shake = Ui.Slider(Row(), "Tremor da câmera", c.shake, 0f, 1f, Mathf.RoundToInt(c.shake * 100f) + "%");
            bool full = Ui.Toggle(Row(), "Tela cheia", c.fullscreen);
            c.showFps = Ui.Toggle(Row(), "Mostrar FPS", c.showFps);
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
            Ui.Text(new Rect(x, y + 10f, w, 60f), "Modelos dos personagens feitos com Meshy (meshy.ai). A lista completa de sons e licenças está em Créditos.", 19f, Ui.Dim);
            if (Ui.Button(new Rect(x, 870f, 300f, 62f), "Pronto", true)) { s_screen = Tela.Nada; if (_dirty) c.Save(); _dirty = false; if (InGame) Recapture(); }
            if (Ui.Button(new Rect(x + 320f, 870f, 240f, 62f), "Créditos")) s_screen = Tela.Creditos;
        }
        bool _dirty;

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
            if (Ui.Button(new Rect(x + 188f, y, 180f, 48f), "Ir ao Rei", false, false, 19f)) Match.DebugIr(1, Mundo.SalasPorMundo);
            if (Ui.Button(new Rect(x + 376f, y, 184f, 48f), "Ir ao Guindaste", false, false, 19f)) Match.DebugIr(2, Mundo.SalasPorMundo);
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
            for (int i = (int)Melhoria.ForcaDoCaminho; i < (int)Melhoria.Total; i++)
            {
                if ((Melhoria)i == Melhoria.ArmaNova) continue;
                if (Ui.Button(new Rect(x + k % 3 * 188f, y + k / 3 * 52f, 184f, 46f), Dados.Descrever((Melhoria)i, me.Classe, me.Ficha).Titulo, false, false, 17f)) { Match.DeTeste.Value = true; Match.ServerDar(me, (Melhoria)i); }
                k++;
            }
        }
    }
}
