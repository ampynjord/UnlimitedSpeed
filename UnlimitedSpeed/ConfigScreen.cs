using System;
using System.Globalization;
using System.Text;
using Sandbox.Graphics.GUI;
using VRageMath;

namespace UnlimitedSpeed
{
    /// <summary>Fenêtre de réglage ouverte depuis le bouton de configuration de Pulsar.</summary>
    class ConfigScreen : MyGuiScreenBase
    {
        const float Width = 0.6f;
        const float Height = 0.46f;
        const float Left = -Width / 2f + 0.03f;
        const float RowHeight = 0.05f;

        readonly SpeedConfig config = SpeedConfig.Current;
        SpeedMode mode;

        MyGuiControlButton modeButton;
        MyGuiControlTextbox globalBox, smallBox, largeBox, playerBox;
        MyGuiControlCheckbox smallCheck, largeCheck, playerCheck;
        string smallFiniteText, largeFiniteText, playerFiniteText;
        bool syncing;

        public ConfigScreen()
            : base(new Vector2(0.5f, 0.5f), MyGuiConstants.SCREEN_BACKGROUND_COLOR, new Vector2(Width, Height), isTopMostScreen: false)
        {
            EnabledBackgroundFade = true;
            m_closeOnEsc = true;
            CloseButtonEnabled = true;
            mode = config.Mode;
            RecreateControls(true);
        }

        public override string GetFriendlyName() => "UnlimitedSpeedConfig";

        public override void RecreateControls(bool constructor)
        {
            base.RecreateControls(constructor);
            AddCaption("Unlimited Speed");

            float y = -Height / 2f + 0.1f;

            AddLabel(y, "Mode");
            modeButton = new MyGuiControlButton(
                new Vector2(0.06f, y), size: new Vector2(0.2f, 0.04f), text: new StringBuilder(ModeText(mode)),
                onButtonClick: _ => CycleMode());
            Controls.Add(modeButton);
            y += RowHeight * 1.4f;

            AddLabel(y, "Global speed (m/s)");
            globalBox = AddBox(y, config.GlobalSpeed);
            y += RowHeight * 1.4f;

            AddLabel(y, "Small grid (m/s)");
            smallBox = AddBox(y, config.SmallGridSpeed);
            smallCheck = AddCheck(y, config.SmallGridUnlimited);
            smallBox.TextChanged += _ => OnGridSettingsChanged();
            smallCheck.IsCheckedChanged = _ => OnGridSettingsChanged();
            y += RowHeight;

            AddLabel(y, "Large grid (m/s)");
            largeBox = AddBox(y, config.LargeGridSpeed);
            largeCheck = AddCheck(y, config.LargeGridUnlimited);
            largeBox.TextChanged += _ => OnGridSettingsChanged();
            largeCheck.IsCheckedChanged = _ => OnGridSettingsChanged();
            y += RowHeight;

            AddLabel(y, "Player jetpack, total (m/s)");
            playerBox = AddBox(y, config.PlayerSpeed);
            playerCheck = AddCheck(y, config.PlayerUnlimited);
            playerCheck.IsCheckedChanged = _ => OnPlayerSettingsChanged();
            playerBox.EnterPressed += _ => OnPlayerSettingsChanged();

            Controls.Add(new MyGuiControlButton(
                new Vector2(0f, Height / 2f - 0.05f), size: new Vector2(0.2f, 0.04f), text: new StringBuilder("Apply"),
                onButtonClick: _ => Apply()));

            ShowModeValues();
        }

        void SetBoxes(float global, float small, float large, float player)
        {
            globalBox.Text = FormatSpeed(global);
            smallBox.Text = FormatSpeed(small);
            largeBox.Text = FormatSpeed(large);
            playerBox.Text = FormatSpeed(player);
        }

        /// <summary>
        /// Affiche les valeurs réellement appliquées par le mode courant : limites vanilla en mode
        /// Game default, plafond moteur et cases illimité cochées en mode Unlimited, limite globale
        /// partout en mode Global, valeurs enregistrées en mode Per category.
        /// </summary>
        void ShowModeValues()
        {
            syncing = true;
            switch (mode)
            {
                case SpeedMode.Unlimited:
                    SetBoxes(SpeedConfig.EngineMax, SpeedConfig.EngineMax, SpeedConfig.EngineMax, SpeedConfig.EngineMax);
                    smallCheck.IsChecked = largeCheck.IsChecked = playerCheck.IsChecked = true;
                    break;
                case SpeedMode.Vanilla:
                    SetBoxes(SpeedConfig.VanillaShipLimit, SpeedConfig.VanillaShipLimit,
                        SpeedConfig.VanillaShipLimit, SpeedConfig.VanillaPlayerLimit);
                    smallCheck.IsChecked = largeCheck.IsChecked = playerCheck.IsChecked = false;
                    break;
                case SpeedMode.Global:
                    float global = SpeedConfig.Clamp(config.GlobalSpeed);
                    SetBoxes(global, global, global, global);
                    smallCheck.IsChecked = largeCheck.IsChecked = playerCheck.IsChecked = false;
                    break;
                default:
                    globalBox.Text = FormatSpeed(config.GlobalSpeed);
                    smallFiniteText = FormatSpeed(config.SmallGridSpeed);
                    largeFiniteText = FormatSpeed(config.LargeGridSpeed);
                    playerFiniteText = FormatSpeed(config.PlayerSpeed);
                    // Put the saved per-category values back (the previous mode may have been Global).
                    smallBox.Text = smallFiniteText;
                    largeBox.Text = largeFiniteText;
                    playerBox.Text = playerFiniteText;
                    smallCheck.IsChecked = config.SmallGridUnlimited;
                    largeCheck.IsChecked = config.LargeGridUnlimited;
                    playerCheck.IsChecked = config.PlayerUnlimited;
                    syncing = false;
                    RefreshCategoryBoxes();
                    EnforcePlayerMinimum();
                    RefreshCategoryBoxes();
                    UpdateEnabledStates();
                    return;
            }
            syncing = false;
            UpdateEnabledStates();
        }

        /// <summary>
        /// En Per category, une ligne cochée Unlimited affiche la vitesse illimitée (plafond moteur)
        /// dans son champ numérique ; décochée, elle retrouve la dernière vitesse finie saisie.
        /// </summary>
        void RefreshCategoryBoxes()
        {
            bool previous = syncing;
            syncing = true;
            string engine = FormatSpeed(SpeedConfig.EngineMax);
            SyncRow(smallBox, smallCheck, ref smallFiniteText, engine);
            SyncRow(largeBox, largeCheck, ref largeFiniteText, engine);
            SyncRow(playerBox, playerCheck, ref playerFiniteText, engine);
            syncing = previous;
        }

        static void SyncRow(MyGuiControlTextbox box, MyGuiControlCheckbox check, ref string finiteText, string engine)
        {
            if (check.IsChecked)
            {
                string current = box.Text.Trim();
                if (current != engine)
                    finiteText = current;
                if (current != engine)
                    box.Text = engine;
            }
            else if (box.Text.Trim() == engine)
            {
                box.Text = finiteText;
            }
            else
            {
                finiteText = box.Text;
            }
        }

        /// <summary>
        /// Garde-fou du mode Per category : si un grid a une vitesse finie, le jetpack ne peut pas
        /// être réglé sous le grid le plus rapide ; si un grid est illimité, le joueur l'est aussi.
        /// </summary>
        void EnforcePlayerMinimum()
        {
            if (mode != SpeedMode.PerCategory) return;
            bool previous = syncing;
            syncing = true;
            if (smallCheck.IsChecked || largeCheck.IsChecked)
            {
                playerCheck.IsChecked = true;
            }
            else if (!playerCheck.IsChecked)
            {
                float fastest = Math.Max(
                    Parse(smallBox, config.SmallGridSpeed),
                    Parse(largeBox, config.LargeGridSpeed));
                if (Parse(playerBox, config.PlayerSpeed) < fastest)
                    playerBox.Text = FormatSpeed(fastest);
            }
            syncing = previous;
        }

        void OnGridSettingsChanged()
        {
            if (syncing || mode != SpeedMode.PerCategory) return;
            RefreshCategoryBoxes();
            EnforcePlayerMinimum();
            RefreshCategoryBoxes();
            UpdateEnabledStates();
        }

        void OnPlayerSettingsChanged()
        {
            if (syncing || mode != SpeedMode.PerCategory) return;
            RefreshCategoryBoxes();
            EnforcePlayerMinimum();
            RefreshCategoryBoxes();
            UpdateEnabledStates();
        }

        /// <summary>Grise les champs sans effet dans le mode courant.</summary>
        void UpdateEnabledStates()
        {
            bool perCategory = mode == SpeedMode.PerCategory;

            globalBox.Enabled = mode == SpeedMode.Global;

            smallCheck.Enabled = largeCheck.Enabled = playerCheck.Enabled = perCategory;
            smallBox.Enabled = perCategory && !smallCheck.IsChecked;
            largeBox.Enabled = perCategory && !largeCheck.IsChecked;
            playerBox.Enabled = perCategory && !playerCheck.IsChecked;
        }

        void AddLabel(float y, string text) =>
            Controls.Add(new MyGuiControlLabel(new Vector2(Left, y), text: text));

        MyGuiControlTextbox AddBox(float y, float value)
        {
            var box = new MyGuiControlTextbox(new Vector2(0.06f, y), FormatSpeed(value), 12)
            {
                Size = new Vector2(0.14f, 0.04f),
            };
            Controls.Add(box);
            return box;
        }

        MyGuiControlCheckbox AddCheck(float y, bool isChecked)
        {
            var check = new MyGuiControlCheckbox(new Vector2(0.185f, y), isChecked: isChecked);
            Controls.Add(check);
            Controls.Add(new MyGuiControlLabel(new Vector2(0.21f, y), text: "Unlimited", textScale: 0.7f));
            return check;
        }

        void CycleMode()
        {
            mode = (SpeedMode)(((int)mode + 1) % 4);
            modeButton.Text = ModeText(mode);
            ShowModeValues();
        }

        static string ModeText(SpeedMode mode)
        {
            switch (mode)
            {
                case SpeedMode.Unlimited: return "Unlimited";
                case SpeedMode.Global: return "Global";
                case SpeedMode.PerCategory: return "Per category";
                default: return "Game default";
            }
        }

        static string FormatSpeed(float value) =>
            value.ToString("0.##", CultureInfo.InvariantCulture);

        static float Parse(MyGuiControlTextbox box, float fallback)
        {
            string text = box.Text.Trim().Replace(',', '.');
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value >= 0f
                ? value
                : fallback;
        }

        void Apply()
        {
            config.Mode = mode;
            switch (mode)
            {
                case SpeedMode.Global:
                    config.GlobalSpeed = Parse(globalBox, config.GlobalSpeed);
                    break;

                case SpeedMode.PerCategory:
                    config.SmallGridUnlimited = smallCheck.IsChecked;
                    config.LargeGridUnlimited = largeCheck.IsChecked;
                    config.PlayerUnlimited = playerCheck.IsChecked
                        || config.SmallGridUnlimited || config.LargeGridUnlimited;
                    // Une ligne Unlimited affiche le plafond moteur dans son champ : on garde la
                    // dernière vitesse finie enregistrée pour la retrouver quand on la décoche.
                    if (!config.SmallGridUnlimited)
                        config.SmallGridSpeed = Parse(smallBox, config.SmallGridSpeed);
                    if (!config.LargeGridUnlimited)
                        config.LargeGridSpeed = Parse(largeBox, config.LargeGridSpeed);
                    if (!config.PlayerUnlimited)
                    {
                        config.PlayerSpeed = Parse(playerBox, config.PlayerSpeed);
                        config.PlayerSpeed = Math.Max(config.PlayerSpeed, config.FastestGridLimit());
                    }
                    break;

                // Game default and Unlimited have no editable values of their own: the stored
                // per-category and global values are kept for when another mode is selected.
            }

            SpeedConfig.Save();
            Plugin.RefreshLoadedGrids();
            CloseScreen();
        }
    }
}
