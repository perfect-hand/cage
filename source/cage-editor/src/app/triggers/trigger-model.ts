import type { ExpressionDto } from './expression-model';
import type { MutationDto } from './mutations-model';
import type { ComparisonOperatorDto } from './comparison-operator-model';

export type { EntityDto, ExpressionDto, TypedValueDto } from './expression-model';
export { newExpression } from './expression-model';
export type { FunctionDto } from './functions-model';
export { newDefaultFunction, newFunction } from './functions-model';
export type { MutationDto } from './mutations-model';
export { newDefaultMutation, newMutation } from './mutations-model';

export type { ComparisonOperatorDto } from './comparison-operator-model';

export interface ExpressionConditionDto {
  left: ExpressionDto;
  operator: ComparisonOperatorDto;
  right: ExpressionDto;
}

export interface TriggerDto {
  id?: string;
  name: string;
  eventName: string;
  conditions: ExpressionConditionDto[];
  actions: MutationDto[];
}
