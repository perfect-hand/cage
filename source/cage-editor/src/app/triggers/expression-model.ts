import type { FunctionDto } from './functions-model';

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

export const expressionTypeOptions = [
  { value: 'LiteralExpression', label: 'Literal' },
  { value: 'VariableExpression', label: 'Variable' },
  { value: 'FunctionExpression', label: 'Function' },
] as const;

export const literalTypeOptions = [
  { value: 'Int', label: 'Integer', initialValue: 0 },
  { value: 'String', label: 'Text', initialValue: '' },
] as const;

export function newLiteralExpression(type: 'Int' | 'String'): Extract<ExpressionDto, { $type: 'LiteralExpression' }> {
  switch (type) {
    case 'Int': return { $type: 'LiteralExpression', value: { type, value: 0 } };
    case 'String': return { $type: 'LiteralExpression', value: { type, value: '' } };
  }
}

export function newExpression(): ExpressionDto {
  return newLiteralExpression('Int');
}

