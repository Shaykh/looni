import { DEFAULT_THEME, mergeThemeOverrides } from '@mantine/core';
import { describe, expect, it } from 'vitest';
import { cssVariablesResolver } from './cssVariables';
import { bannerColors } from './EnvironmentBanner';
import { theme } from './theme';

// jsdom ne calcule pas les contrastes : les couleurs de texte sont vérifiées ici (WCAG 2.1, 1.4.3).
const merged = mergeThemeOverrides(DEFAULT_THEME, theme) as typeof DEFAULT_THEME;
const variables = cssVariablesResolver(merged).light;
const primary = merged.colors[merged.primaryColor]![merged.primaryShade as number]!;
const white = '#ffffff';
const black = '#000000'; // theme.black vaut « #000 ».

function luminance(hex: string): number {
  const [r, g, b] = [1, 3, 5].map((start) => {
    const channel = parseInt(hex.slice(start, start + 2), 16) / 255;
    return channel <= 0.03928 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4;
  }) as [number, number, number];
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

function ratio(first: string, second: string): number {
  const [high, low] = [luminance(first), luminance(second)].sort((a, b) => b - a) as [
    number,
    number,
  ];
  return (high + 0.05) / (low + 0.05);
}

describe('text contrast', () => {
  it.each([
    ['secondary text on white', variables['--mantine-color-dimmed']!, white],
    ['field errors on white', variables['--mantine-color-error']!, white],
    ['links and outlined buttons on white', primary, white],
    ['filled button label', white, primary],
    // Survol des boutons « subtle » et « outline » : fond teinté à 10 % environ.
    ['primary text on its light background', primary, merged.colors[merged.primaryColor]![0]],
    ['body text on a red alert', black, merged.colors.red[0]],
    ['body text on a green alert', black, merged.colors[merged.primaryColor]![0]],
    ['environment banner', bannerColors.text, bannerColors.background],
  ])('US013_%s reaches 4.5:1', (_, text, background) => {
    expect(ratio(text, background)).toBeGreaterThanOrEqual(4.5);
  });
});
