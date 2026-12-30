# Fusionne les surcharges de recette dans le realm du depot (seule source). Entree : [realm, surcharges].
.[0] as $realm
| .[1] as $overrides
| ($overrides.clients | keys) as $ids
| ($ids - [$realm.clients[].clientId]) as $unknown
| if ($unknown | length) > 0 then error("Client absent du realm : \($unknown | join(", "))") else . end
| $realm
| .displayName = $overrides.displayName
| .displayNameHtml = $overrides.displayNameHtml
| .smtpServer = $overrides.smtpServer
| .clients |= map(. * ($overrides.clients[.clientId] // {}))
