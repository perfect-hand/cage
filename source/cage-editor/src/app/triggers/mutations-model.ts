import { newExpression } from './expression-model';
import type { ExpressionDto } from './expression-model';

export type MutationDto =
  | { $type: 'CompositeMutation'; mutations: MutationDto[] }
  | { $type: 'ForEachEntityMutation'; loopVariable: string; list: ExpressionDto; mutations: MutationDto[] }
  | { $type: 'RepeatMutation'; times: ExpressionDto; mutations: MutationDto[] }
  | { $type: 'MoveEntityMutation'; entityToMove: ExpressionDto; sourceEntity: ExpressionDto; sourceAttribute: string; targetEntity: ExpressionDto; targetAttribute: string }
  | { $type: 'SetIntegerAttributeMutation'; entity: ExpressionDto; attribute: string; newValue: ExpressionDto }
  | { $type: 'ShuffleEntityListMutation'; entity: ExpressionDto; attribute: string };

export type MutationField = { key: string; label: string; kind: 'text' | 'expression' };
export interface MutationDefinition {
  label: string;
  fields: MutationField[];
  create: () => MutationDto;
}

export const mutationDefinitions: Record<MutationDto['$type'], MutationDefinition> = {
  CompositeMutation: {
    label: 'Composite',
    fields: [],
    create: () => ({ $type: 'CompositeMutation', mutations: [] }),
  },
  ForEachEntityMutation: {
    label: 'For each entity',
    fields: [
      { key: 'loopVariable', label: 'Loop variable', kind: 'text' },
      { key: 'list', label: 'Entity list', kind: 'expression' },
    ],
    create: () => ({ $type: 'ForEachEntityMutation', loopVariable: 'entity', list: newExpression(), mutations: [] }),
  },
  RepeatMutation: {
    label: 'Repeat',
    fields: [{ key: 'times', label: 'Times', kind: 'expression' }],
    create: () => ({ $type: 'RepeatMutation', times: newExpression(), mutations: [] }),
  },
  MoveEntityMutation: {
    label: 'Move entity',
    fields: [
      { key: 'entityToMove', label: 'Entity to move', kind: 'expression' },
      { key: 'sourceEntity', label: 'Source entity', kind: 'expression' },
      { key: 'sourceAttribute', label: 'Source attribute', kind: 'text' },
      { key: 'targetEntity', label: 'Target entity', kind: 'expression' },
      { key: 'targetAttribute', label: 'Target attribute', kind: 'text' },
    ],
    create: () => ({
      $type: 'MoveEntityMutation',
      entityToMove: newExpression(),
      sourceEntity: newExpression(),
      sourceAttribute: '',
      targetEntity: newExpression(),
      targetAttribute: '',
    }),
  },
  SetIntegerAttributeMutation: {
    label: 'Set integer attribute',
    fields: [
      { key: 'entity', label: 'Entity', kind: 'expression' },
      { key: 'attribute', label: 'Attribute', kind: 'text' },
      { key: 'newValue', label: 'New value', kind: 'expression' },
    ],
    create: () => ({
      $type: 'SetIntegerAttributeMutation',
      entity: newExpression(),
      attribute: '',
      newValue: newExpression(),
    }),
  },
  ShuffleEntityListMutation: {
    label: 'Shuffle entity list',
    fields: [
      { key: 'entity', label: 'Entity', kind: 'expression' },
      { key: 'attribute', label: 'Attribute', kind: 'text' },
    ],
    create: () => ({ $type: 'ShuffleEntityListMutation', entity: newExpression(), attribute: '' }),
  },
};

export const mutationOptions = Object.entries(mutationDefinitions).map(([value, definition]) => ({
  value: value as MutationDto['$type'],
  label: definition.label,
}));

export function newMutation(type: MutationDto['$type']): MutationDto {
  return mutationDefinitions[type].create();
}

export function newDefaultMutation(): MutationDto {
  return newMutation('SetIntegerAttributeMutation');
}
