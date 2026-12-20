# Règle d'or : un code qui se lit comme un bon livre

Ce texte est chargé à chaque séance par un import dans le `CLAUDE.md` du projet. Il vaut pour tous les langages du projet.

Le code dit lui-même ce qu'il fait et pourquoi, à quelqu'un qui le lit pour la première fois sans l'auteur à côté : un autre membre de l'équipe, la personne qui relit la PR, toi dans trois mois.

## Sur les lignes que tu écris ou modifies

Le code voisin que la demande ne touche pas reste tel quel.

1. **Fais parler le code avant d'écrire un commentaire.** Quand une expression demande un effort pour être comprise (un calcul, une condition à plusieurs termes), range son résultat dans une variable dont le nom dit ce qu'elle veut dire pour le métier. Une variable de plus vaut mieux qu'une ligne compacte.
2. **Choisis la lisibilité plutôt qu'une optimisation non mesurée.** Une variable, un appel ou une fonction de plus sont permis s'ils rendent le code plus clair. Garde une forme plus rapide mais plus dure à lire seulement quand une mesure (temps, mémoire, charge) ou la demande montre le besoin, et écris cette raison dans un commentaire à côté.
3. **Enveloppe un appel dans une fonction quand elle pose la question dans les mots de l'appelant** (section suivante). Sinon, appelle directement.
4. **Contrôle les noms et les commentaires** avec la section « Niveau du code » du skill `code:standards`.

## Une fonction qui en enveloppe une autre

**Permis** quand l'appelant et l'appelé ne parlent pas du même métier. La fonction traduit la question de l'appelé en question de l'appelant, et porte la règle de l'appelant. Quand cette règle demande plusieurs contrôles, comme ci-dessous, ils restent réunis à un seul endroit.

Exemple : le service de paiement répond à « ce paiement peut-il passer ? » ; l'inscription demande « ce cheval peut-il s'inscrire ? ».

```python
class Horse:
    def can_register(self) -> bool:
        registration_fee_payable = payment_service.is_payment_possible(self.owner, REGISTRATION_FEE)
        vaccinations_valid = health_service.are_vaccinations_valid(self)
        return registration_fee_payable and vaccinations_valid
```

**Pas permis** quand le nom de la fonction redit la question de l'appelé avec d'autres mots. Test : si l'appel d'origine se lit aussi bien que le nom qui le remplace, la fonction n'ajoute qu'un détour : appelle directement.

Exemple : `positions.latest(courier.id)` dit déjà « la dernière position du livreur » ; l'envelopper dans `get_last_known_position(courier)` n'ajoute rien.

Cette section ne juge que la lisibilité. Une fonction qui enveloppe un appel pour une autre raison (remplacer un service externe par un mock, ajouter un retry ou un log) se juge avec le red flag RF4 de `common-rules.md` et le skill `code:patterns`.

Une fonction permise par cette section est la « raison nommée » que demande RF4 (« un helper pour deux appels d'une ligne »).

## Ce qui vérifie cette règle

- Le linter de chaque langage du projet, lancé par la CI (à mettre en place).
- Un membre qui n'a pas écrit le code relit la PR et répond à une question (section « Relecture » du modèle de PR) : « Est-ce que je comprends ce que fait ce code, et pourquoi, sans demander à son auteur ? »
- L'agent `change-reviewer` pose la même question sur le diff (mode diff, point 12) ; il complète la relecture humaine, il ne la remplace pas.
