import { createTheme, type MantineColorsTuple } from '@mantine/core';

// Vert PNMT (hypothese : aucune charte graphique fournie).
const pnmtGreen: MantineColorsTuple = [
  '#ecf8f1',
  '#d9eee2',
  '#aedcc2',
  '#80ca9f',
  '#5bbb82',
  '#43b16f',
  '#35ac65',
  '#269654',
  '#1b7a43',
  '#0a6634',
];

const systemFonts =
  'system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif';

export const theme = createTheme({
  colors: { pnmt: pnmtGreen },
  primaryColor: 'pnmt',
  primaryShade: 8,
  fontFamily: systemFonts,
  headings: { fontFamily: systemFonts },
  defaultRadius: 'sm',
});
