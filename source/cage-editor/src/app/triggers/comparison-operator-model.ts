export const comparisonOperatorOptions = [
  { value: 'Equal', label: 'Equal' },
  { value: 'NotEqual', label: 'Not equal' },
  { value: 'LessThan', label: 'Less than' },
  { value: 'LessThanOrEqual', label: 'Less than or equal' },
  { value: 'GreaterThan', label: 'Greater than' },
  { value: 'GreaterThanOrEqual', label: 'Greater than or equal' },
] as const;

export type ComparisonOperatorDto = typeof comparisonOperatorOptions[number]['value'];
