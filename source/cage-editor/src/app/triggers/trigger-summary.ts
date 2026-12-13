import { comparisonOperatorOptions } from './comparison-operator-model';
import { ExpressionDto } from './expression-model';
import { functionDefinitions } from './functions-model';
import { MutationDto, mutationDefinitions } from './mutations-model';
import { ExpressionConditionDto } from './trigger-model';

export function expressionSummary(expression: ExpressionDto): string {
  switch (expression.$type) {
    case 'VariableExpression': return expression.name;
    case 'LiteralExpression':
      switch (expression.value.type) {
        case 'String': return JSON.stringify(expression.value.value);
        case 'Int': return String(expression.value.value);
        case 'Entity': return `Entity ${expression.value.value.id}`;
        case 'EntityList': return `[${expression.value.value.map((entity) => `Entity ${entity.id}`).join(', ')}]`;
      }
    case 'FunctionExpression': {
      const fn = expression.function;
      const definition = functionDefinitions[fn.$type];
      const fields = fn as unknown as Record<string, ExpressionDto>;
      return `${definition.label}(${definition.fields.map((field) => expressionSummary(fields[field.key])).join(', ')})`;
    }
  }
}

export function operatorSummary(operator: ExpressionConditionDto['operator']): string {
  return comparisonOperatorOptions.find((option) => option.value === operator)?.label ?? operator;
}

export function conditionSummary(condition: ExpressionConditionDto): string {
  return `${expressionSummary(condition.left)} ${operatorSummary(condition.operator)} ${expressionSummary(condition.right)}`;
}

export function mutationFieldSummary(mutation: MutationDto, key: string, kind: 'text' | 'expression'): string {
  const value = (mutation as unknown as Record<string, string | ExpressionDto>)[key];
  return kind === 'text' ? JSON.stringify(value) : expressionSummary(value as ExpressionDto);
}

export function mutationSummary(mutation: MutationDto): string {
  const definition = mutationDefinitions[mutation.$type];
  const fields = definition.fields.map((field) => `${field.label}: ${mutationFieldSummary(mutation, field.key, field.kind)}`);
  if ('mutations' in mutation) {
    fields.push(`Actions: [${mutation.mutations.map(mutationSummary).join('; ')}]`);
  }
  return fields.length ? `${definition.label} (${fields.join(', ')})` : definition.label;
}
