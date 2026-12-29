# Game Features

Each game feature is described in a dedicated section with three parts:

1. Conceptual feature - like it would be described in a physical rulebook ("capability" in traditional architectural terms)
2. Reason for the feature - required to justify the existence and additional technical complexity caused by it ("requirement" in traditional architectural terms)
3. Implementation of the feature - how this is implemented in CaGE ("component" in traditional architectural terms)


## Players

Each participant of a match is called a _player_. There are human and AI players. Players can be _active_ or _inactive_.

Without any player taking at least a single action, the game state can not change or advance (or it would be fully automated, and thus more or less pointless), and the game cannot end. Distinguishing between human and AI players helps CaGE determine when to automatically advance the game. In most games, not all players are allowed to take action at the same time, so we need to track which players are active.

In CaGE, players are simple entities with the built-in tags `Player.Human`, `Player.AI`, `Player.Active` and/or `Player.Inactive`.


## Card Owners & Controllers

The _owner_ of a card is the player who started the game with it in their deck. Its _controller_ is the player who is currently allowed to make decision for that card, e.g. activate its abilities.

In some card games, abilities allow players to take control of a card in play, effectively changing its controller. Other cards might be able to cancel that effect again, so we need to keep track of its original owner.

In CaGE, owners and controllers of cards are tracked by the built-in attributes `Card.Owner` and `Card.Controller`, both of type Entity and pointing to player entities.

