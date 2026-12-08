import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { JsonPipe } from '@angular/common';
import { EntityDto, ExpressionDto, FunctionDto, TypedValueDto, newExpression, newFunction } from './trigger-model';

type FunctionField = { key: string; label: string };
const functionFields: Record<FunctionDto['$type'], FunctionField[]> = {
  AddFunction: [{ key: 'operand1', label: 'First operand' }, { key: 'operand2', label: 'Second operand' }],
  EntityAtIndexFunction: [{ key: 'list', label: 'Entity list' }, { key: 'index', label: 'Index' }],
  EntityAttributeValueFunction: [{ key: 'entity', label: 'Entity' }, { key: 'attributeName', label: 'Attribute name' }],
  FindEntitiesByTagFunction: [{ key: 'tag', label: 'Tag' }],
};

@Component({
  selector: 'expression-editor',
  imports: [JsonPipe],
  templateUrl: './expression-editor.html',
  styleUrl: './trigger-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExpressionEditor {
  @Input({ required: true }) expression!: ExpressionDto;
  @Input() readOnly = false;
  @Output() readonly expressionChange = new EventEmitter<ExpressionDto>();
  readonly functionTypes = Object.keys(functionFields) as FunctionDto['$type'][];
  integerError = false;
  jsonError = false;

  setType(type: string): void {
    this.integerError = false;
    this.jsonError = false;
    if (type === 'LiteralExpression') this.emit(newExpression());
    else if (type === 'VariableExpression') this.emit({ $type: type, name: '' });
    else if (type === 'FunctionExpression') this.emit({ $type: type, function: newFunction('AddFunction') });
  }

  setLiteralType(type: string): void {
    this.integerError = false;
    this.jsonError = false;
    const values: Record<string, TypedValueDto> = {
      Int: { type: 'Int', value: 0 }, String: { type: 'String', value: '' },
      Entity: { type: 'Entity', value: { id: 0, attributes: {}, tags: [] } },
      EntityList: { type: 'EntityList', value: [] },
    };
    if (values[type]) this.emit({ $type: 'LiteralExpression', value: values[type] });
  }

  setEntityJson(input: HTMLTextAreaElement): void {
    if (this.expression.$type !== 'LiteralExpression') return;
    const literal = this.expression.value;
    if (literal.type !== 'Entity' && literal.type !== 'EntityList') return;
    try {
      const value: unknown = JSON.parse(input.value);
      if (literal.type === 'Entity' && this.isEntity(value)) {
        this.jsonError = false;
        this.emit({ ...this.expression, value: { type: 'Entity', value } });
      } else if (literal.type === 'EntityList' && Array.isArray(value) && value.every(item => this.isEntity(item))) {
        this.jsonError = false;
        this.emit({ ...this.expression, value: { type: 'EntityList', value } });
      } else {
        throw new Error('Invalid entity');
      }
    } catch {
      input.value = JSON.stringify(literal.value, null, 2);
      this.jsonError = true;
    }
  }

  private isEntity(value: unknown): value is EntityDto {
    if (typeof value !== 'object' || value === null || Array.isArray(value)) return false;
    const entity = value as Record<string, unknown>;
    if (!Number.isInteger(entity['id']) || (entity['id'] as number) < -2147483648 || (entity['id'] as number) > 2147483647 ||
        typeof entity['attributes'] !== 'object' || entity['attributes'] === null || Array.isArray(entity['attributes']) ||
        !Array.isArray(entity['tags']) || !entity['tags'].every(tag => typeof tag === 'string')) return false;
    return Object.values(entity['attributes'] as Record<string, unknown>).every(item => this.isTypedValue(item));
  }

  private isTypedValue(value: unknown): boolean {
    if (typeof value !== 'object' || value === null || Array.isArray(value)) return false;
    const typed = value as Record<string, unknown>;
    switch (typed['type']) {
      case 'Int': return Number.isInteger(typed['value']) && (typed['value'] as number) >= -2147483648 && (typed['value'] as number) <= 2147483647;
      case 'String': return typeof typed['value'] === 'string';
      case 'Entity': return this.isEntity(typed['value']);
      case 'EntityList': return Array.isArray(typed['value']) && typed['value'].every(item => this.isEntity(item));
      default: return false;
    }
  }

  setLiteral(input: HTMLInputElement): void {
    if (this.expression.$type !== 'LiteralExpression') return;
    const literal = this.expression.value;
    const value = input.value;
    if (literal.type === 'Int') {
      const number = Number(value);
      if (value.trim() === '' || !/^-?\d+$/.test(value) || !Number.isInteger(number) || number < -2147483648 || number > 2147483647) {
        input.value = String(literal.value);
        this.integerError = true;
        return;
      }
      this.integerError = false;
      this.emit({ ...this.expression, value: { type: 'Int', value: number } });
    } else if (literal.type === 'String') {
      this.emit({ ...this.expression, value: { type: 'String', value } });
    }
  }

  fields(fn: FunctionDto): FunctionField[] { return functionFields[fn.$type]; }
  field(fn: FunctionDto, key: string): ExpressionDto {
    return (fn as unknown as Record<string, ExpressionDto>)[key];
  }
  setFunctionField(fn: FunctionDto, key: string, value: ExpressionDto): void {
    this.emit({ $type: 'FunctionExpression', function: { ...fn, [key]: value } });
  }
  setFunction(type: string): void {
    if (this.functionTypes.includes(type as FunctionDto['$type'])) {
      this.emit({ $type: 'FunctionExpression', function: newFunction(type as FunctionDto['$type']) });
    }
  }
  emit(expression: ExpressionDto): void { if (!this.readOnly) this.expressionChange.emit(expression); }
}
