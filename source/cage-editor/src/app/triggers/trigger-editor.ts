import { ChangeDetectionStrategy, Component, EventEmitter, inject, Input, OnChanges, Output } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ExpressionDto } from './expression-model';
import { functionDefinitions } from './functions-model';
import { ExpressionConditionDto, TriggerDto, newExpression } from './trigger-model';
import { ComparisonOperatorDto, comparisonOperatorOptions } from './comparison-operator-model';
import { eventVariables, gameEventOptions, newDefaultEventName } from './game-event-model';
import { MutationDto, mutationDefinitions, newDefaultMutation, newMutation } from './mutations-model';
import { TriggerPartDialog, TriggerPartDialogData } from './trigger-part-dialog';
import { conditionSummary, expressionSummary, mutationFieldSummary, mutationSummary, operatorSummary } from './trigger-summary';

/**
 * Controlled editor: the host owns persistence and feeds each emitted value back
 * through `triggers`. No input objects are mutated.
 */
@Component({
  selector: 'trigger-editor',
  imports: [NgTemplateOutlet, MatButtonModule, MatIconModule, MatTooltipModule],
  templateUrl: './trigger-editor.html',
  styleUrl: './trigger-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TriggerEditor implements OnChanges {
  private readonly dialog = inject(MatDialog);
  @Input() triggers: TriggerDto[] = [];
  @Input() readOnly = false;
  @Output() readonly triggersChange = new EventEmitter<TriggerDto[]>();
  @Output() readonly saveTrigger = new EventEmitter<number>();
  @Output() readonly deleteTrigger = new EventEmitter<number>();
  selectedTriggerIndex: number | null = null;
  selectedPart: { kind: 'condition'; index: number } | { kind: 'action'; path: number[] } | null = null;
  searchTerm = '';
  readonly eventOptions = gameEventOptions;
  readonly conditionSummary = conditionSummary;
  readonly expressionSummary = expressionSummary;
  readonly mutationSummary = mutationSummary;
  readonly mutationFieldSummary = mutationFieldSummary;
  readonly operatorSummary = operatorSummary;
  readonly mutationDefinitions = mutationDefinitions;

  ngOnChanges(): void {
    if (this.selectedTriggerIndex === null && this.triggers.length) {
      this.selectedTriggerIndex = 0;
    } else if (this.selectedTriggerIndex !== null && this.selectedTriggerIndex >= this.triggers.length) {
      this.selectedTriggerIndex = this.triggers.length ? this.triggers.length - 1 : null;
      this.selectedPart = null;
    }
    const trigger = this.selectedTrigger();
    if (this.selectedPart && (!trigger || (this.selectedPart.kind === 'condition'
      ? this.selectedPart.index >= trigger.conditions.length
      : !this.actionAt(trigger.actions, this.selectedPart.path)))) this.selectedPart = null;
  }

  addTrigger(): void {
    this.selectedTriggerIndex = this.triggers.length;
    this.selectedPart = null;
    this.emit([...this.triggers, { name: 'New trigger', eventName: newDefaultEventName(), conditions: [], actions: [] }]);
  }
  filteredTriggers(): { trigger: TriggerDto; index: number }[] {
    const searchTerm = this.searchTerm.trim().toLowerCase();
    return this.triggers.map((trigger, index) => ({ trigger, index }))
      .filter(({ trigger }) => trigger.name.toLowerCase().includes(searchTerm));
  }
  selectTrigger(index: number): void {
    if (this.selectedTriggerIndex !== index) this.selectedPart = null;
    this.selectedTriggerIndex = index;
  }
  selectedTrigger(): TriggerDto | undefined {
    return this.selectedTriggerIndex === null ? undefined : this.triggers[this.selectedTriggerIndex];
  }
  isKnownEvent(eventName: string): boolean {
    return this.eventOptions.some((option) => option.value === eventName);
  }
  eventVariables(eventName: string): string[] {
    return eventVariables(eventName);
  }
  selectedEventVariables(): string[] {
    const trigger = this.selectedTrigger();
    return trigger ? this.eventVariables(trigger.eventName) : [];
  }
  replaceTrigger(index: number, trigger: TriggerDto): void {
    this.emit(this.triggers.map((item, i) => i === index ? trigger : item));
  }
  addCondition(index: number, trigger: TriggerDto): void {
    this.selectedPart = { kind: 'condition', index: trigger.conditions.length };
    this.replaceTrigger(index, { ...trigger, conditions: [...trigger.conditions, { left: newExpression(), operator: 'Equal', right: newExpression() }] });
  }
  replaceCondition(index: number, trigger: TriggerDto, conditionIndex: number, condition: ExpressionConditionDto): void {
    this.replaceTrigger(index, { ...trigger, conditions: trigger.conditions.map((item, i) => i === conditionIndex ? condition : item) });
  }
  removeCondition(index: number, trigger: TriggerDto, conditionIndex: number): void {
    this.partRemoved('condition', conditionIndex);
    this.replaceTrigger(index, { ...trigger, conditions: trigger.conditions.filter((_, i) => i !== conditionIndex) });
  }
  moveCondition(index: number, trigger: TriggerDto, conditionIndex: number, offset: number): void {
    const target = conditionIndex + offset;
    if (target < 0 || target >= trigger.conditions.length) return;
    const conditions = [...trigger.conditions];
    [conditions[conditionIndex], conditions[target]] = [conditions[target], conditions[conditionIndex]];
    this.partMoved('condition', conditionIndex, target);
    this.replaceTrigger(index, { ...trigger, conditions });
  }
  operator(value: string): ComparisonOperatorDto {
    return comparisonOperatorOptions.find((option) => option.value === value)?.value ?? 'Equal';
  }
  actionAt(actions: MutationDto[], path: number[]): MutationDto | undefined {
    let action: MutationDto | undefined;
    for (const index of path) {
      action = actions[index];
      if (!action) return undefined;
      actions = 'mutations' in action ? action.mutations : [];
    }
    return action;
  }
  private updateActions(actions: MutationDto[], parent: number[], update: (items: MutationDto[]) => MutationDto[]): MutationDto[] {
    if (!parent.length) return update(actions);
    const [index, ...rest] = parent;
    return actions.map((action, i) => i === index && 'mutations' in action
      ? { ...action, mutations: this.updateActions(action.mutations, rest, update) } : action);
  }
  addAction(index: number, trigger: TriggerDto, parent: number[] = []): void {
    const siblings = parent.length ? this.actionAt(trigger.actions, parent) : undefined;
    const count = parent.length && siblings && 'mutations' in siblings ? siblings.mutations.length : trigger.actions.length;
    this.selectedPart = { kind: 'action', path: [...parent, count] };
    this.replaceTrigger(index, { ...trigger, actions: this.updateActions(trigger.actions, parent, (items) => [...items, newDefaultMutation()]) });
  }
  replaceAction(index: number, trigger: TriggerDto, path: number[], action: MutationDto): void {
    const parent = path.slice(0, -1), actionIndex = path[path.length - 1];
    this.replaceTrigger(index, { ...trigger, actions: this.updateActions(trigger.actions, parent,
      (items) => items.map((item, i) => i === actionIndex ? action : item)) });
  }
  removeAction(index: number, trigger: TriggerDto, path: number[]): void {
    const parent = path.slice(0, -1), actionIndex = path[path.length - 1];
    this.adjustActionSelection(parent, actionIndex);
    this.replaceTrigger(index, { ...trigger, actions: this.updateActions(trigger.actions, parent,
      (items) => items.filter((_, i) => i !== actionIndex)) });
  }
  moveAction(index: number, trigger: TriggerDto, path: number[], offset: number): void {
    const parent = path.slice(0, -1), actionIndex = path[path.length - 1], target = actionIndex + offset;
    const owner = parent.length ? this.actionAt(trigger.actions, parent) : undefined;
    const siblings = parent.length ? (owner && 'mutations' in owner ? owner.mutations : []) : trigger.actions;
    if (target < 0 || target >= siblings.length) return;
    this.adjustActionSelection(parent, actionIndex, target);
    this.replaceTrigger(index, { ...trigger, actions: this.updateActions(trigger.actions, parent, (items) => {
      const result = [...items];
      [result[actionIndex], result[target]] = [result[target], result[actionIndex]];
      return result;
    }) });
  }
  /**
   * Preserve selection when an action or one of its ancestors is moved or a
   * sibling is removed. `parent` is the path to the affected sibling list;
   * `from` is its index being removed, or swapped with `to` when provided.
   * Paths contain one index per level, starting at the root.
   */
  private adjustActionSelection(parent: number[], from: number, to?: number): void {
    if (this.selectedPart?.kind !== 'action') return;
    const path = this.selectedPart.path;
    // A selection outside this sibling list cannot be affected.
    if (path.length <= parent.length || !parent.every((value, i) => path[i] === value)) return;
    const index = path[parent.length];
    let replacement = index;
    if (to === undefined) {
      // Removing an ancestor removes the selection; later siblings shift left.
      if (index === from) {
        this.selectedPart = null;
        return;
      }
      if (index > from) replacement = index - 1;
    } else {
      // A move swaps two siblings, including any selected descendants.
      if (index === from) replacement = to;
      else if (index === to) replacement = from;
    }
    this.selectedPart = { kind: 'action', path: [...parent, replacement, ...path.slice(parent.length + 1)] };
  }
  isSelectedAction(path: number[]): boolean {
    return this.selectedPart?.kind === 'action' && this.selectedPart.path.length === path.length &&
      path.every((value, i) => this.selectedPart?.kind === 'action' && this.selectedPart.path[i] === value);
  }
  actionLabel(path: number[]): string { return path.map((index) => index + 1).join('.'); }
  selectCondition(index: number): void { this.selectedPart = { kind: 'condition', index }; }
  selectAction(path: number[]): void { this.selectedPart = { kind: 'action', path }; }
  private partRemoved(kind: 'condition', index: number): void {
    if (this.selectedPart?.kind !== kind) return;
    if (this.selectedPart.index === index) this.selectedPart = null;
    else if (this.selectedPart.index > index) this.selectedPart = { kind, index: this.selectedPart.index - 1 };
  }
  private partMoved(kind: 'condition', from: number, to: number): void {
    if (this.selectedPart?.kind !== kind) return;
    if (this.selectedPart.index === from) this.selectedPart = { kind, index: to };
    else if (this.selectedPart.index === to) this.selectedPart = { kind, index: from };
  }
  expressionField(expression: ExpressionDto, key: string): ExpressionDto {
    return ((expression as Extract<ExpressionDto, { $type: 'FunctionExpression' }>).function as unknown as Record<string, ExpressionDto>)[key];
  }
  expressionFunction(expression: ExpressionDto) {
    return expression.$type === 'FunctionExpression' ? functionDefinitions[expression.function.$type] : undefined;
  }
  mutationExpression(action: MutationDto, key: string): ExpressionDto {
    return (action as unknown as Record<string, ExpressionDto>)[key];
  }
  private expressionAt(expression: ExpressionDto, path: string[]): ExpressionDto {
    return path.reduce((current, key) => this.expressionField(current, key), expression);
  }
  private replaceExpression(expression: ExpressionDto, path: string[], value: ExpressionDto): ExpressionDto {
    if (!path.length) return value;
    if (expression.$type !== 'FunctionExpression') return expression;
    const [key, ...rest] = path;
    return { ...expression, function: { ...expression.function, [key]: this.replaceExpression(this.expressionField(expression, key), rest, value) } };
  }
  editCondition(trigger: TriggerDto, index: number, part: 'left' | 'operator' | 'right', path: string[] = []): void {
    const condition = trigger.conditions[index];
    this.editPart(trigger, {
      title: part === 'operator' ? 'Comparison' : `${part === 'left' ? 'Left' : 'Right'} expression`,
      kind: part === 'operator' ? 'operator' : 'expression',
      value: part === 'operator' ? condition.operator : this.expressionAt(condition[part], path), availableVariables: this.eventVariables(trigger.eventName),
    }, (value) => {
      if (part === 'operator') this.replaceCondition(this.selectedTriggerIndex!, trigger, index, { ...condition, operator: this.operator(value as string) });
      else this.replaceCondition(this.selectedTriggerIndex!, trigger, index, { ...condition, [part]: this.replaceExpression(condition[part], path, value as ExpressionDto) });
    });
  }
  editAction(trigger: TriggerDto, path: number[], part: string, kind: 'text' | 'expression' | 'actionType', title: string, expressionPath: string[] = []): void {
    const action = this.actionAt(trigger.actions, path);
    if (!action) return;
    const field = (action as unknown as Record<string, string | ExpressionDto>)[part];
    const value = kind === 'actionType' ? action.$type : kind === 'expression' ? this.expressionAt(field as ExpressionDto, expressionPath) : field;
    const availableVariables = this.eventVariables(trigger.eventName);
    for (let depth = 1; depth < path.length; depth++) {
      const ancestor = this.actionAt(trigger.actions, path.slice(0, depth));
      if (ancestor?.$type === 'ForEachEntityMutation' && ancestor.loopVariable.trim()) availableVariables.push(ancestor.loopVariable);
    }
    this.editPart(trigger, { title, kind, value, availableVariables }, (result) => {
      const updated = kind === 'actionType' ? newMutation(result as MutationDto['$type']) :
        { ...action, [part]: kind === 'expression' ? this.replaceExpression(field as ExpressionDto, expressionPath, result as ExpressionDto) : result };
      this.replaceAction(this.selectedTriggerIndex!, trigger, path, updated);
    });
  }
  private editPart(trigger: TriggerDto, data: TriggerPartDialogData, apply: (value: string | ExpressionDto | MutationDto) => void): void {
    if (this.readOnly) return;
    const triggerIndex = this.selectedTriggerIndex;
    this.dialog.open(TriggerPartDialog, { data }).afterClosed().subscribe((value: string | ExpressionDto | MutationDto | undefined) => {
      if (value !== undefined && !this.readOnly && this.selectedTriggerIndex === triggerIndex && this.selectedTrigger() === trigger) apply(value);
    });
  }
  private emit(triggers: TriggerDto[]): void { if (!this.readOnly) this.triggersChange.emit(triggers); }
}
