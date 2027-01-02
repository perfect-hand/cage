import { MatchHistoryDto } from './match-history-model';

export interface MatchAttributeValueDto {
  type: string;
  value: unknown;
}

export interface MatchEntityDto {
  Id: number;
  Attributes: Record<string, MatchAttributeValueDto>;
  Tags: string[];
}

export interface MatchEventDto {
  $type: string;
  [property: string]: unknown;
}

export interface MatchStateDto {
  Match: {
    EntityManager: { Entities: MatchEntityDto[] };
    EventManager: { HandledEvents: MatchEventDto[] };
  }
}

export interface MatchDetailsDto extends MatchHistoryDto {
  match: MatchStateDto;
}
