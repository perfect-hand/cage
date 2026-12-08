/** JSON shapes used by the simulation's polymorphic converters. */
export interface EntityDto {
  id: number;
  attributes: Record<string, TypedValueDto>;
  tags: string[];
}

export type TypedValueDto =
  | { type: 'Int'; value: number }
  | { type: 'String'; value: string }
  | { type: 'Entity'; value: EntityDto }
  | { type: 'EntityList'; value: EntityDto[] };

export type ExpressionDto =
  | { $type: 'LiteralExpression'; value: TypedValueDto }
  | { $type: 'VariableExpression'; name: string }
  | { $type: 'FunctionExpression'; function: FunctionDto };

export type FunctionDto =
  | { $type: 'AddFunction'; operand1: ExpressionDto; operand2: ExpressionDto }
  | { $type: 'EntityAtIndexFunction'; list: ExpressionDto; index: ExpressionDto }
  | { $type: 'EntityAttributeValueFunction'; entity: ExpressionDto; attributeName: ExpressionDto }
  | { $type: 'FindEntitiesByTagFunction'; tag: ExpressionDto };

export type MutationDto =
  | { $type: 'CompositeMutation'; mutations: MutationDto[] }
  | { $type: 'ForEachEntityMutation'; loopVariable: string; list: ExpressionDto; mutations: MutationDto[] }
  | { $type: 'RepeatMutation'; times: ExpressionDto; mutations: MutationDto[] }
  | { $type: 'MoveEntityMutation'; entityToMove: ExpressionDto; sourceEntity: ExpressionDto; sourceAttribute: string; targetEntity: ExpressionDto; targetAttribute: string }
  | { $type: 'SetIntegerAttributeMutation'; entity: ExpressionDto; attribute: string; newValue: ExpressionDto }
  | { $type: 'ShuffleEntityListMutation'; entity: ExpressionDto; attribute: string };

/** ComparisonOperator is serialized as a number by System.Text.Json by default. */
export type ComparisonOperatorDto = 0 | 1 | 2 | 3 | 4 | 5;
export interface ExpressionConditionDto {
  left: ExpressionDto;
  operator: ComparisonOperatorDto;
  right: ExpressionDto;
}

export interface TriggerDto {
  id?: string;
  revision?: string;
  order: number;
  eventName: string;
  conditions: ExpressionConditionDto[];
  actions: MutationDto[];
}

export function newExpression(): ExpressionDto {
  return { $type: 'LiteralExpression', value: { type: 'Int', value: 0 } };
}

export function newFunction(type: FunctionDto['$type']): FunctionDto {
  switch (type) {
    case 'AddFunction': return { $type: type, operand1: newExpression(), operand2: newExpression() };
    case 'EntityAtIndexFunction': return { $type: type, list: newExpression(), index: newExpression() };
    case 'EntityAttributeValueFunction': return { $type: type, entity: newExpression(), attributeName: newExpression() };
    case 'FindEntitiesByTagFunction': return { $type: type, tag: newExpression() };
  }
}

export function newMutation(type: MutationDto['$type']): MutationDto {
  switch (type) {
    case 'CompositeMutation': return { $type: type, mutations: [] };
    case 'ForEachEntityMutation': return { $type: type, loopVariable: '', list: newExpression(), mutations: [] };
    case 'RepeatMutation': return { $type: type, times: newExpression(), mutations: [] };
    case 'MoveEntityMutation': return { $type: type, entityToMove: newExpression(), sourceEntity: newExpression(), sourceAttribute: '', targetEntity: newExpression(), targetAttribute: '' };
    case 'SetIntegerAttributeMutation': return { $type: type, entity: newExpression(), attribute: '', newValue: newExpression() };
    case 'ShuffleEntityListMutation': return { $type: type, entity: newExpression(), attribute: '' };
  }
}
