/** Jour civil « AAAA-MM-JJ » affiché sans conversion de fuseau. */
export function formatDay(day: string | null | undefined): string {
  if (!day) {
    return '';
  }
  const [year, month, date] = day.slice(0, 10).split('-');
  return `${date}/${month}/${year}`;
}

export function formatDateTime(value: string | null | undefined): string {
  return value
    ? new Intl.DateTimeFormat('fr-FR', {
        dateStyle: 'short',
        timeStyle: 'short',
        timeZone: 'Africa/Abidjan',
      }).format(new Date(value))
    : '';
}

/** Jour courant au sens de l'API (UTC, heure d'Abidjan). */
export function today(): string {
  return new Date().toISOString().slice(0, 10);
}

export function addYears(day: string, years: number): string {
  const date = new Date(`${day}T00:00:00Z`);
  date.setUTCFullYear(date.getUTCFullYear() + years);
  return date.toISOString().slice(0, 10);
}
