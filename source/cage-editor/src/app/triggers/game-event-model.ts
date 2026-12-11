export const gameEventDefinitions = {
  MatchInitializationEvent: {
    label: 'Match initialization',
    variables: [],
  },
  IntegerAttributeChangedEvent: {
    label: 'Integer attribute changed',
    variables: [
      { name: 'eventEntity', label: 'Changed entity' },
      { name: 'eventAttribute', label: 'Changed attribute' },
      { name: 'eventOldValue', label: 'Previous value' },
      { name: 'eventNewValue', label: 'New value' },
    ],
  },
} as const;

export type GameEventName = keyof typeof gameEventDefinitions;

export const gameEventOptions = Object.entries(gameEventDefinitions).map(([value, definition]) => ({
  value: value as GameEventName,
  label: definition.label,
}));

export function eventVariables(eventName: string): string[] {
  if (!Object.hasOwn(gameEventDefinitions, eventName)) return [];
  return gameEventDefinitions[eventName as GameEventName].variables.map(({ name }) => name);
}

export function newDefaultEventName(): GameEventName {
  return 'MatchInitializationEvent';
}
