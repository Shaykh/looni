// Libelles des codes d'erreur stables (PNMT-CI-Guide-Conception-Technique.md, A7).
export const errorMessagesFr = {
  'request.invalid': 'La demande contient des paramètres invalides.',
  'validation.failed': 'Certaines données saisies sont invalides. Vérifiez les champs signalés.',
  'auth.required': 'Vous devez vous connecter pour continuer.',
  'auth.mfa-required': 'Votre rôle exige une authentification à deux facteurs.',
  'access.denied': 'Vous n’avez pas les droits nécessaires pour effectuer cette action.',
  'access.out-of-scope': 'Cette ressource ne relève pas de votre périmètre.',
  'access.login-required': 'Connectez-vous pour accéder à ce contenu.',
  'access.institution-only': 'Ce contenu est réservé aux membres de l’établissement.',
  'access.guests-only': 'Ce contenu est réservé aux personnes invitées.',
  'document.not-found': 'Ce document est introuvable ou ne vous est pas accessible.',
  'document.embargoed': 'Ce contenu est sous embargo et n’est pas encore consultable.',
  'document.withdrawn': 'Ce document a été retiré.',
  'document.incomplete': 'Le dossier est incomplet. Complétez les éléments signalés.',
  'document.invalid-transition': 'Cette action n’est pas possible dans l’état actuel du document.',
  'document.self-validation-forbidden':
    'Vous ne pouvez pas valider un document dont vous êtes l’auteur ou le déposant.',
  'document.main-file-not-ready':
    'Le fichier principal est en cours de traitement ou a été rejeté.',
  'document.invalid-specific-metadata':
    'Les informations propres à ce type de document ne sont pas conformes.',
  'rights.authorization-required':
    'Une autorisation enregistrée est nécessaire pour élargir la diffusion.',
  'rights.download-less-restrictive':
    'Le téléchargement ne peut pas être plus ouvert que la consultation.',
  'file.too-large': 'Le fichier est trop volumineux.',
  'file.unsupported-type': 'Ce format de fichier n’est pas accepté.',
  'file.checksum-mismatch':
    'Le fichier reçu ne correspond pas au fichier envoyé. Veuillez recommencer l’envoi.',
  'concurrency.precondition-required':
    'La version de la ressource n’a pas été précisée. Rechargez la page puis réessayez.',
  'concurrency.stale':
    'Cette ressource a été modifiée entre-temps. Rechargez la page avant de recommencer.',
  'organization.invalid-parent-type':
    'Ce type d’unité ne peut pas être rattaché à l’unité parente choisie.',
  'user.role-not-assignable': 'Vous n’êtes pas autorisé à attribuer ce rôle.',
  'batch.not-assigned': 'Ce lot n’est pas affecté à votre organisme.',
  'batch.closed': 'Ce lot est clos.',
  'user.self-change-forbidden':
    'Vous ne pouvez pas effectuer cette action sur votre propre compte.',
  'organization.not-found': 'Cet établissement ou cette unité est introuvable.',
  'discipline.not-found': 'Cette discipline est introuvable.',
  'user.not-found': 'Ce compte est introuvable ou ne vous est pas accessible.',
  'user.role-assignment-not-found': 'Cette attribution de rôle est introuvable.',
  'affiliation.not-found': 'Cette affiliation est introuvable.',
  'affiliation.request-not-found': 'Cette demande d’affiliation est introuvable.',
  'organization.duplicate': 'Ce nom ou ce sigle est déjà utilisé.',
  'organization.has-active-children': 'Désactivez ou déplacez d’abord les sous-unités actives.',
  'organization.email-domain-taken':
    'Ce domaine de courriel est déjà déclaré par un autre établissement.',
  'discipline.duplicate-code': 'Ce code de discipline est déjà utilisé.',
  'user.duplicate-email': 'Un compte existe déjà avec cette adresse de courriel.',
  'user.last-national-admins':
    'Il doit toujours rester au moins deux administrateurs nationaux actifs.',
  'user.role-already-assigned': 'Ce rôle est déjà attribué à ce compte sur ce périmètre.',
  'affiliation.request-pending': 'Vous avez déjà une demande en attente pour cet établissement.',
  'affiliation.request-already-decided': 'Cette demande d’affiliation a déjà été traitée.',
  'organization.invalid-move': 'Cette unité ne peut pas être déplacée à cet endroit.',
  'identity.unavailable':
    'Le service de gestion des comptes est momentanément indisponible. Réessayez plus tard.',
  'server.error': 'Une erreur interne est survenue. Veuillez réessayer plus tard.',
} as const satisfies Record<string, string>;
