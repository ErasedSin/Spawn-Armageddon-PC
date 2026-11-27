using System.Collections.Generic;

namespace SpawnNative
{
    static class Strings
    {
        public static string Lang = "pt";

        static readonly Dictionary<string, string[]> table = new Dictionary<string, string[]>
        {
            { "subtitle", new[] { "PC  ·  NATIVO", "PC  ·  NATIVE" } },
            { "header_line", new[] { "Recompilado do GameCube. Use o seu próprio disco.", "Recompiled from the GameCube. Use your own disc." } },
            { "tab_game", new[] { "JOGO", "GAME" } },
            { "tab_video", new[] { "VÍDEO", "VIDEO" } },
            { "tab_audio", new[] { "ÁUDIO", "AUDIO" } },
            { "tab_pad", new[] { "CONTROLE", "CONTROLLER" } },
            { "tab_keys", new[] { "TECLADO", "KEYBOARD" } },
            { "play", new[] { "JOGAR", "PLAY" } },
            { "save", new[] { "SALVAR", "SAVE" } },
            { "saved", new[] { "Configurações salvas.", "Settings saved." } },
            { "playing", new[] { "Jogando... (Esc na janela fecha o jogo; F11 alterna a tela cheia)", "Playing... (Esc in the window closes the game; F11 toggles fullscreen)" } },

            { "disc", new[] { "ARQUIVO DO JOGO", "GAME FILE" } },
            { "browse", new[] { "Procurar...", "Browse..." } },
            { "disc_help", new[] { "Use a sua cópia de Spawn: Armageddon de GameCube (EUA, GPWEAF), em ISO ou GCM. Um arquivo RVZ precisa ser convertido para ISO antes: no Dolphin, clique com o botão direito no jogo e escolha \"Converter arquivo\".", "Use your own copy of Spawn: Armageddon for GameCube (USA, GPWEAF), as ISO or GCM. An RVZ file must be converted to ISO first: in Dolphin, right-click the game and choose \"Convert File\"." } },
            { "disc_ok", new[] { "Spawn: Armageddon encontrado (GPWEAF).", "Spawn: Armageddon found (GPWEAF)." } },
            { "disc_missing", new[] { "Escolha o arquivo do jogo.", "Choose the game file." } },
            { "disc_rvz", new[] { "Este arquivo é RVZ/WIA. Converta para ISO no Dolphin.", "This file is RVZ/WIA. Convert it to ISO in Dolphin." } },
            { "disc_other", new[] { "Este arquivo é outro jogo ({0}). É preciso o Spawn: Armageddon dos EUA (GPWEAF).", "This file is another game ({0}). It must be the US Spawn: Armageddon (GPWEAF)." } },
            { "disc_bad", new[] { "Este arquivo não é uma imagem de disco de GameCube.", "This file is not a GameCube disc image." } },
            { "folder", new[] { "Abrir a pasta do jogo", "Open the game folder" } },
            { "folder_help", new[] { "Lá ficam o spawn.ini, os saves (memcard_a), o cache de shaders e o log da última partida.", "It holds spawn.ini, the saves (memcard_a), the shader cache and the last session's log." } },
            { "gpu", new[] { "Usar a placa de vídeo dedicada", "Use the dedicated graphics card" } },
            { "gpu_help", new[] { "Em notebooks com duas placas, o Windows pode abrir o jogo na integrada, bem mais lenta. Isto marca o jogo como \"Alto desempenho\" nas configurações de gráficos do Windows.", "On laptops with two GPUs, Windows may run the game on the integrated one, which is much slower. This marks the game as \"High performance\" in the Windows graphics settings." } },
            { "launcher_lang", new[] { "Idioma", "Language" } },

            { "resolution", new[] { "Resolução interna", "Internal resolution" } },
            { "aniso", new[] { "Filtro anisotrópico", "Anisotropic filtering" } },
            { "aniso_off", new[] { "Desligado", "Off" } },
            { "aniso_help", new[] { "Deixa nítidas as texturas do chão e das paredes vistas de lado ou de longe. 4x quase não pesa.", "Keeps floor and wall textures sharp at an angle or far away. 4x costs almost nothing." } },
            { "res_native", new[] { "Nativa (480p)", "Native (480p)" } },
            { "res_help", new[] { "Quanto maior, mais nítido e mais pesado para a placa de vídeo.", "Higher is sharper and heavier on the graphics card." } },
            { "widescreen", new[] { "Widescreen 16:9", "Widescreen 16:9" } },
            { "widescreen_help", new[] { "Mostra mais do cenário dos lados. Desligado, a imagem fica 4:3 como no console.", "Shows more of the scene at the sides. Off, the picture is 4:3 like the console." } },
            { "fullscreen", new[] { "Tela cheia", "Fullscreen" } },
            { "fullscreen_help", new[] { "No jogo, F11 ou Alt+Enter alternam a qualquer momento.", "In game, F11 or Alt+Enter switch at any time." } },
            { "vsync", new[] { "V-Sync", "V-Sync" } },
            { "vsync_help", new[] { "Evita cortes na imagem; pode acrescentar um pouco de atraso.", "Avoids tearing; may add a little delay." } },
            { "interp", new[] { "60 FPS (quadros intermediários)", "60 FPS (in-between frames)" } },
            { "interp_help", new[] { "O jogo roda a 30 FPS. Isto desenha um quadro no meio de cada dois, deixando a imagem a 60. Pesa na placa de vídeo; em PCs fracos, use com 720p ou menos. Experimental.", "The game runs at 30 FPS. This draws a frame between every two, so the picture runs at 60. Heavy on the graphics card; on weak PCs use it at 720p or lower. Experimental." } },

            { "volume", new[] { "Volume", "Volume" } },
            { "audio_buffer", new[] { "Folga do áudio", "Audio buffer" } },
            { "audio_buffer_help", new[] { "Se o som falhar quando o FPS cai, aumente. Mais folga deixa o som um pouco atrasado em relação à imagem.", "If the sound breaks up when the FPS drops, raise it. More buffer makes the sound lag the picture a little." } },
            { "background", new[] { "Som com a janela fora de foco", "Sound while the window is in the background" } },
            { "background_help", new[] { "Desligado, o jogo fica mudo quando outro programa está na frente.", "Off, the game goes silent while another program is in front." } },

            { "buttons", new[] { "BOTÕES", "BUTTONS" } },
            { "sticks", new[] { "ANALÓGICOS", "STICKS" } },
            { "test", new[] { "TESTE", "TEST" } },
            { "press_pad", new[] { "Aperte um botão...", "Press a button..." } },
            { "press_key", new[] { "Aperte uma tecla...", "Press a key..." } },
            { "capture_help", new[] { "Clique num botão e aperte o novo no controle. Botão direito limpa. Esc cancela.", "Click a button, then press the new one on the controller. Right-click clears. Esc cancels." } },
            { "capture_help_keys", new[] { "Clique e aperte a nova tecla. Botão direito limpa. Esc cancela.", "Click, then press the new key. Right-click clears. Esc cancels." } },
            { "none", new[] { "(nada)", "(none)" } },
            { "main_stick", new[] { "Analógico", "Control stick" } },
            { "c_stick", new[] { "C-Stick (câmera)", "C-Stick (camera)" } },
            { "use", new[] { "Usar", "Use" } },
            { "deadzone", new[] { "Zona morta", "Dead zone" } },
            { "sensitivity", new[] { "Sensibilidade", "Sensitivity" } },
            { "curve", new[] { "Curva", "Curve" } },
            { "invert_x", new[] { "Inverter X", "Invert X" } },
            { "invert_y", new[] { "Inverter Y", "Invert Y" } },
            { "trigger", new[] { "Clique do L/R no gatilho", "L/R click on the trigger" } },
            { "rumble", new[] { "Vibração", "Rumble" } },
            { "rumble_strength", new[] { "Força da vibração", "Rumble strength" } },
            { "rumble_test", new[] { "Testar vibração", "Test rumble" } },
            { "slot", new[] { "Controle", "Controller" } },
            { "slot_auto", new[] { "Automático", "Automatic" } },
            { "defaults", new[] { "Restaurar padrão", "Restore defaults" } },
            { "pad_none", new[] { "Nenhum controle conectado", "No controller connected" } },
            { "pad_on", new[] { "Controle {0} conectado", "Controller {0} connected" } },
            { "test_help", new[] { "Ponto cinza: o analógico de verdade. Verde: o que o jogo recebe. O octógono é o limite de um controle de GameCube.", "Grey dot: the real stick. Green: what the game gets. The octagon is a GameCube controller's limit." } },
            { "key_strength", new[] { "Força do analógico no teclado", "Keyboard stick strength" } },

            { "gc_a", new[] { "A", "A" } },
            { "gc_b", new[] { "B", "B" } },
            { "gc_x", new[] { "X", "X" } },
            { "gc_y", new[] { "Y", "Y" } },
            { "gc_z", new[] { "Z", "Z" } },
            { "gc_l", new[] { "L", "L" } },
            { "gc_r", new[] { "R", "R" } },
            { "gc_start", new[] { "Start", "Start" } },
            { "gc_dpad_up", new[] { "Direcional ↑", "D-Pad ↑" } },
            { "gc_dpad_down", new[] { "Direcional ↓", "D-Pad ↓" } },
            { "gc_dpad_left", new[] { "Direcional ←", "D-Pad ←" } },
            { "gc_dpad_right", new[] { "Direcional →", "D-Pad →" } },
            { "gc_stick_up", new[] { "Analógico ↑", "Stick ↑" } },
            { "gc_stick_down", new[] { "Analógico ↓", "Stick ↓" } },
            { "gc_stick_left", new[] { "Analógico ←", "Stick ←" } },
            { "gc_stick_right", new[] { "Analógico →", "Stick →" } },
            { "gc_c_up", new[] { "C-Stick ↑", "C-Stick ↑" } },
            { "gc_c_down", new[] { "C-Stick ↓", "C-Stick ↓" } },
            { "gc_c_left", new[] { "C-Stick ←", "C-Stick ←" } },
            { "gc_c_right", new[] { "C-Stick →", "C-Stick →" } },

            { "no_game_exe", new[] { "O jogo não foi encontrado ({0}). A pasta \"game\" precisa ficar ao lado do launcher.", "The game was not found ({0}). The \"game\" folder must sit next to the launcher." } },
            { "fix_disc", new[] { "Escolha primeiro um arquivo do jogo válido na aba JOGO.", "First choose a valid game file in the GAME tab." } },
            { "crashed", new[] { "O jogo fechou com erro (código 0x{0:X8}). As últimas linhas do log:\n\n{1}\n\nO log completo está em {2}.", "The game closed with an error (code 0x{0:X8}). The log's last lines:\n\n{1}\n\nThe full log is in {2}." } },
            { "footer", new[] { "Projeto de fãs, sem ligação com a Namco ou a Todd McFarlane Productions. Use a sua cópia do jogo.", "Fan project, not affiliated with Namco or Todd McFarlane Productions. Use your own copy of the game." } },
        };

        public static string T(string key)
        {
            string[] pair;
            if (!table.TryGetValue(key, out pair)) return key;
            return Lang == "en" ? pair[1] : pair[0];
        }
    }
}
