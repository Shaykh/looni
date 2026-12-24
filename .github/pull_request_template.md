## Itération / tâches

<!-- Ex. : Iteration 00, taches 9 a 10 (ou point de revue REV-xxx) -->

## Note de réalisation mise à jour

<!-- realisation/docs/implementation-notes/iteration-NN.md : section concernée -->

## Checklist

- [ ] Le changement est relié à une tâche de plan d'itération (ou à un point de revue `REV-xxx`).
- [ ] Contrats mis à jour **avant** le code si nécessaire (OpenAPI, catalogue d'événements, sécurité).
- [ ] Chaque nouvel endpoint : `operationId` du contrat, politique `POL-xxx`, contrôle de portée dans le handler, tests autorisé/refusé.
- [ ] Chaque nouvel événement : entrée au catalogue, publication via Outbox, consommateur idempotent, test de contrat.
- [ ] Migrations : nommées, réversibles ou procédure documentée, testées sur base vide et sur base peuplée.
- [ ] Aucune donnée personnelle dans les logs ni les événements ; aucun secret commité.
- [ ] Tests ajoutés pour chaque critère d'acceptation traité ; CI verte ; aucun test désactivé sans décision écrite.
- [ ] Codes d'erreur nouveaux ajoutés au catalogue (A7).
- [ ] Accessibilité vérifiée pour toute nouvelle page (axe sans violation).
- [ ] Note de réalisation de l'itération mise à jour (livré, écarts, décisions).
