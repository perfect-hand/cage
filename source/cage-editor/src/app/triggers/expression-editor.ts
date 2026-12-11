import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { ExpressionDto, FunctionDto, TypedValueDto, newExpression, newFunction } from './trigger-model';

type FunctionField = { key: string; label: string };
const functionFields: Record<FunctionDto['$type'], FunctionField[]> = {
  AddFunction: [{ key: 'operand1', label: 'First operand' }, { key: 'operand2', label: 'Second operand' }],
  EntityAtIndexFunction: [{ key: 'list', label: 'Entity list' }, { key: 'index', label: 'Index' }],
  EntityAttributeValueFunction: [{ key: 'entity', label: 'Entity' }, { key: 'attributeName', label: 'Attribute name' }],
  FindEntitiesByTagFunction: [{ key: 'tag', label: 'Tag' }],
};

@Component({
  selector: 'expression-editor',
  templateUrl: './expression-editor.html',
  styleUrl: './trigger-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExpressionEditor {
  @Input({ required: true }) expression!: ExpressionDto;
  @Input() availableVariables: string[] = [];
  @Input() readOnly = false;
  @Output() readonly expressionChange = new EventEmitter<ExpressionDto>();
  readonly functionTypes = Object.keys(functionFields) as FunctionDto['$type'][];
  integerError = false;

  setType(type: string): void {
    this.integerError = false;
    if (type === 'LiteralExpression') this.emit(newExpression());
    else if (type === 'VariableExpression' && this.availableVariables.length) {
      this.emit({ $type: type, name: this.availableVariables[0] });
    } else if (type === 'FunctionExpression') {
      this.emit({ $type: type, function: newFunction('AddFunction') });
    }
  }

  setLiteralType(type: string): void {
    this.integerError = false;
    const values: Record<string, TypedValueDto> = {
      Int: { type: 'Int', value: 0 }, String: { type: 'String', value: '' },
    };
    if (values[type]) this.emit({ $type: 'LiteralExpression', value: values[type] });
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
  variableOptions(): string[] {
    if (this.expression.$type !== 'VariableExpression' ||
        this.availableVariables.includes(this.expression.name)) return this.availableVariables;
    return [this.expression.name, ...this.availableVariables];
  }
  setVariable(value: string): void {
    if (this.availableVariables.includes(value)) this.emit({ $type: 'VariableExpression', name: value });
  }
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
