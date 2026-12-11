import { newExpression } from './expression-model';
import type { ExpressionDto } from './expression-model';

export type FunctionDto =
  | { $type: 'AddFunction'; operand1: ExpressionDto; operand2: ExpressionDto }
  | { $type: 'EntityAtIndexFunction'; list: ExpressionDto; index: ExpressionDto }
  | { $type: 'EntityAttributeValueFunction'; entity: ExpressionDto; attributeName: ExpressionDto }
  | { $type: 'FindEntitiesByTagFunction'; tag: ExpressionDto };

export type FunctionField = { key: string; label: string };
export interface FunctionDefinition {
  label: string;
  fields: FunctionField[];
  create: () => FunctionDto;
}

export const functionDefinitions: Record<FunctionDto['$type'], FunctionDefinition> = {
  AddFunction: {
    label: 'Add',
    fields: [{ key: 'operand1', label: 'First operand' }, { key: 'operand2', label: 'Second operand' }],
    create: () => ({ $type: 'AddFunction', operand1: newExpression(), operand2: newExpression() }),
  },
  EntityAtIndexFunction: {
    label: 'Entity at index',
    fields: [{ key: 'list', label: 'Entity list' }, { key: 'index', label: 'Index' }],
    create: () => ({ $type: 'EntityAtIndexFunction', list: newExpression(), index: newExpression() }),
  },
  EntityAttributeValueFunction: {
    label: 'Entity attribute value',
    fields: [{ key: 'entity', label: 'Entity' }, { key: 'attributeName', label: 'Attribute name' }],
    create: () => ({ $type: 'EntityAttributeValueFunction', entity: newExpression(), attributeName: newExpression() }),
  },
  FindEntitiesByTagFunction: {
    label: 'Find entities by tag',
    fields: [{ key: 'tag', label: 'Tag' }],
    create: () => ({ $type: 'FindEntitiesByTagFunction', tag: newExpression() }),
  },
};

export const functionOptions = Object.entries(functionDefinitions).map(([value, definition]) => ({
  value: value as FunctionDto['$type'],
  label: definition.label,
}));

export function newFunction(type: FunctionDto['$type']): FunctionDto {
  return functionDefinitions[type].create();
}

export function newDefaultFunction(): FunctionDto {
  return newFunction('AddFunction');
}
