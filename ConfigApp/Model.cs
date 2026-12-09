using System.Collections.Generic;

namespace DS4EmulatorConfig
{
    public enum FieldKind { Text, Bool, Number, Key, Profile }

    public class ConfigField
    {
        public string Section;
        public string Key;
        public string Label;
        public string Help;
        public FieldKind Kind;
        public string Default;
        public bool NeedsRestart;

        public ConfigField(string section, string key, FieldKind kind, string def, string label, string help, bool needsRestart = false)
        {
            Section = section; Key = key; Kind = kind; Default = def; Label = label; Help = help; NeedsRestart = needsRestart;
        }
    }

    public class ConfigGroup
    {
        public string Title;
        public List<ConfigField> Fields = new List<ConfigField>();
        public ConfigGroup(string title, params ConfigField[] fields) { Title = title; Fields.AddRange(fields); }
    }

    public class Binding
    {
        public string Key;
        public string Label;
        public Binding(string key, string label) { Key = key; Label = label; }
    }

    public class BindingGroup
    {
        public string Title;
        public List<Binding> Items = new List<Binding>();
        public BindingGroup(string title, params Binding[] items) { Title = title; Items.AddRange(items); }
    }

    public static class Schema
    {
        private const string KM = "KeyboardMouse";

        public static readonly List<ConfigGroup> ConfigGroups = new List<ConfigGroup>
        {
            new ConfigGroup("Ativação",
                new ConfigField(KM, "ActivateOnlyInWindow", FieldKind.Text, "PlayStation Plus", "Janela (título exato)",
                    "O emulador só funciona quando esta janela está em foco. Ex.: chiaki-ng"),
                new ConfigField(KM, "ActivateOnlyInWindow2", FieldKind.Text, "PS4 Remote Play", "Janela alternativa",
                    "Segundo título de janela aceito."),
                new ConfigField(KM, "ActivateInAnyWindow", FieldKind.Bool, "0", "Ativar em qualquer janela",
                    "Funciona mesmo fora do chiaki-ng. Alt+F3 alterna isso durante o uso."),
                new ConfigField(KM, "ActivateAlways", FieldKind.Bool, "0", "Ignorar controles Xbox conectados",
                    "Sempre usa teclado e mouse, mesmo com um controle Xbox conectado.", true)),

            new ConfigGroup("Mouse (câmera)",
                new ConfigField(KM, "SmoothMouse", FieldKind.Bool, "1", "Movimento suave",
                    "Lê o movimento real do mouse (sem a aceleração do Windows) e o converte em velocidade contínua do analógico. Desligado = modo antigo do emulador."),
                new ConfigField(KM, "MouseSmoothing", FieldKind.Number, "20", "Suavização (ms)",
                    "Janela de tempo usada para suavizar o movimento. Menor = mais rápido de reagir, maior = mais fluido. Só no movimento suave."),
                new ConfigField(KM, "SensX", FieldKind.Number, "15", "Sensibilidade horizontal (X)", "Valores maiores giram a câmera mais rápido. Aceita decimais."),
                new ConfigField(KM, "SensY", FieldKind.Number, "15", "Sensibilidade vertical (Y)", "Valores maiores giram a câmera mais rápido. Aceita decimais."),
                new ConfigField("Main", "InvertX", FieldKind.Bool, "0", "Inverter eixo X", ""),
                new ConfigField("Main", "InvertY", FieldKind.Bool, "0", "Inverter eixo Y", ""),
                new ConfigField(KM, "DeadZone", FieldKind.Number, "0", "Zona morta", "Empurrão mínimo do analógico quando o mouse se move, para vencer a zona morta do jogo (ex.: 25)."),
                new ConfigField(KM, "EnableCentering", FieldKind.Bool, "1", "Prender o cursor no centro",
                    "Necessário para o mouse controlar a câmera."),
                new ConfigField(KM, "StopCenteringKey", FieldKind.Key, "C", "Tecla para soltar o cursor (com Alt)",
                    "Alt + esta tecla liga/desliga a centralização do cursor.")),

            new ConfigGroup("Perfis",
                new ConfigField(KM, "DefaultProfile", FieldKind.Profile, "Default.ini", "Perfil inicial", "Perfil carregado quando o emulador inicia."),
                new ConfigField(KM, "NextProfileKey", FieldKind.Key, "NONE", "Próximo perfil", "Tecla ou botão do mouse que troca para o próximo perfil."),
                new ConfigField(KM, "PrevProfileKey", FieldKind.Key, "NONE", "Perfil anterior", "Tecla ou botão do mouse que volta ao perfil anterior."),
                new ConfigField(KM, "ShowProfileNotification", FieldKind.Bool, "1", "Mostrar aviso ao trocar de perfil", ""),
                new ConfigField(KM, "NotificationDuration", FieldKind.Number, "1500", "Duração do aviso (ms)", ""),
                new ConfigField(KM, "NotificationPrefix", FieldKind.Text, "Profile", "Texto antes do nome do perfil", "Ex.: Perfil")),

            new ConfigGroup("Cursor e tela",
                new ConfigField(KM, "HideCursorWhenActive", FieldKind.Bool, "0", "Esconder o cursor quando ativo",
                    "Esconde o cursor só enquanto a janela configurada está em foco e o cursor está preso."),
                new ConfigField(KM, "HideCursorAfterStart", FieldKind.Bool, "0", "Esconder o cursor ao iniciar", "Alt+F2 alterna durante o uso.", true),
                new ConfigField(KM, "HideTaskBarInFullScreen", FieldKind.Bool, "1", "Esconder a barra de tarefas no modo tela cheia", ""),
                new ConfigField(KM, "FullScreenTopOffset", FieldKind.Number, "-50", "Deslocamento do topo no modo tela cheia", "")),

            new ConfigGroup("Analógicos e gatilhos",
                new ConfigField(KM, "SwapSticks", FieldKind.Bool, "0", "Trocar analógicos (mouse no esquerdo)", ""),
                new ConfigField(KM, "EmulateLeftAnalogStick", FieldKind.Bool, "0", "Analógico esquerdo gradual", "WASD acelera aos poucos em vez de ir direto ao máximo."),
                new ConfigField(KM, "AnalogStickStep", FieldKind.Number, "15", "Passo do analógico gradual", ""),
                new ConfigField(KM, "EmulateAnalogTriggers", FieldKind.Bool, "0", "Gatilhos graduais (L2/R2)", ""),
                new ConfigField(KM, "AnalogTriggerStep", FieldKind.Number, "15", "Passo dos gatilhos graduais", "")),

            new ConfigGroup("Avançado",
                new ConfigField(KM, "SleepTimeOut", FieldKind.Number, "1", "Intervalo de leitura (ms)", "Menor = mais responsivo, mais uso de CPU.")),
        };

        public static readonly ConfigGroup MechanicGroup = new ConfigGroup("Teclas e ajuste",
            new ConfigField("MechanicMode", "HoldKey", FieldKind.Key, "MOUSE-SIDE1-BTN", "Tecla do modo mecânica (segurar)",
                "Enquanto estiver pressionada, o modo fica ativo. Ao soltar, tudo volta ao normal."),
            new ConfigField("MechanicMode", "MirrorKey", FieldKind.Key, "F", "Tecla de espelhar (segurar)",
                "Com ela pressionada, o analógico esquerdo espelha o direito (ligação direta). Sem ela, só o direito se move."),
            new ConfigField("MechanicMode", "Sensitivity", FieldKind.Number, "3", "Sensibilidade do mouse",
                "Quanto o analógico anda por movimento do mouse. Maior = chega à borda com menos movimento."),
            new ConfigField("MechanicMode", "MirrorY", FieldKind.Bool, "0", "Espelhar também o eixo vertical",
                "Desligado: cima/baixo iguais nos dois analógicos (padrão da ligação direta). Ligado: invertidos."),
            new ConfigField("MechanicMode", "ShowNotification", FieldKind.Bool, "1", "Mostrar aviso ao ativar", ""),
            new ConfigField("MechanicMode", "NotificationText", FieldKind.Text, "Modo mecanica", "Texto do aviso", ""));

        public static readonly List<BindingGroup> BindingGroups = new List<BindingGroup>
        {
            new BindingGroup("Analógico esquerdo (movimento)",
                new Binding("LEFT-STICK-UP", "Cima"), new Binding("LEFT-STICK-DOWN", "Baixo"),
                new Binding("LEFT-STICK-LEFT", "Esquerda"), new Binding("LEFT-STICK-RIGHT", "Direita")),
            new BindingGroup("Botões",
                new Binding("CROSS", "✕  Xis"), new Binding("CIRCLE", "○  Círculo"),
                new Binding("SQUARE", "□  Quadrado"), new Binding("TRIANGLE", "△  Triângulo")),
            new BindingGroup("Ombros e gatilhos",
                new Binding("L1", "L1"), new Binding("R1", "R1"), new Binding("L2", "L2 (gatilho)"), new Binding("R2", "R2 (gatilho)")),
            new BindingGroup("Pressionar analógicos",
                new Binding("L3", "L3 (analógico esquerdo)"), new Binding("R3", "R3 (analógico direito)")),
            new BindingGroup("Direcional",
                new Binding("DPAD-UP", "Cima"), new Binding("DPAD-DOWN", "Baixo"), new Binding("DPAD-LEFT", "Esquerda"), new Binding("DPAD-RIGHT", "Direita")),
            new BindingGroup("Sistema",
                new Binding("OPTIONS", "Options"), new Binding("SHARE", "Share / Create"),
                new Binding("TOUCHPAD", "Touchpad (clique)"), new Binding("PS", "PS")),
            new BindingGroup("Touchpad: primeiro toque",
                new Binding("TOUCHPAD-FIRST-UP", "Cima"), new Binding("TOUCHPAD-FIRST-DOWN", "Baixo"),
                new Binding("TOUCHPAD-FIRST-LEFT", "Esquerda"), new Binding("TOUCHPAD-FIRST-RIGHT", "Direita")),
            new BindingGroup("Touchpad: segundo toque",
                new Binding("TOUCHPAD-SECOND-UP", "Cima"), new Binding("TOUCHPAD-SECOND-DOWN", "Baixo"),
                new Binding("TOUCHPAD-SECOND-LEFT", "Esquerda"), new Binding("TOUCHPAD-SECOND-RIGHT", "Direita")),
            new BindingGroup("Touchpad: deslizar",
                new Binding("TOUCHPAD-SWIPE-UP", "Cima"), new Binding("TOUCHPAD-SWIPE-DOWN", "Baixo"),
                new Binding("TOUCHPAD-SWIPE-LEFT", "Esquerda"), new Binding("TOUCHPAD-SWIPE-RIGHT", "Direita")),
            new BindingGroup("Sensor de movimento",
                new Binding("MOTION-SHAKING", "Sacudir"),
                new Binding("MOTION-X-ADD", "Inclinar X +"), new Binding("MOTION-X-SUB", "Inclinar X −"),
                new Binding("MOTION-Y-ADD", "Inclinar Y +"), new Binding("MOTION-Y-SUB", "Inclinar Y −"),
                new Binding("MOTION-Z-ADD", "Girar Z +"), new Binding("MOTION-Z-SUB", "Girar Z −")),
        };
    }
}
