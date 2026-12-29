/** Date civile `AAAA-MM-JJ` en `JJ/MM/AAAA`, sans passer par un fuseau. */
export function formatCivilDate(value: string): string {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
  return match ? `${match[3]}/${match[2]}/${match[1]}` : value;
}

/** Jour civil d'un horodatage, a l'heure d'Abidjan. */
export function formatDay(value: string): string {
  return new Intl.DateTimeFormat('fr-FR', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    timeZone: 'Africa/Abidjan',
  }).format(new Date(value));
}
