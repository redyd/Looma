// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

namespace Looma.Presentation.Themes;

public class ThemeOverrideDto
{
    public string? Name { get; set; }

    /// <summary>"Dark" bascule les contrôles de la librairie (Semi/Ursa) en variante sombre ; absent = clair.</summary>
    public string? Variant { get; set; }
    public AccentColors? Accent { get; set; }
    public PrimaryColors? Primary { get; set; }
    public TextColors? Text { get; set; }
    public BackgroundColors? Background { get; set; }
    public StateColors? State { get; set; }
    public BorderColors? Borders { get; set; }
    public ButtonColors? Buttons { get; set; }
    public FormColors? Forms { get; set; }
    public SurfaceColors? Surfaces { get; set; }
    public NavigationColors? Navigation { get; set; }
    public RibbonColors? Ribbons { get; set; }
    public ElementColors? Elements { get; set; }
    public NotificationColors? Notifications { get; set; }
    public ChartColors? Charts { get; set; }
    public SheetColors? Sheet { get; set; }
}
