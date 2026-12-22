import { toQueryParams } from './query-params';

describe('toQueryParams', () => {
  it('should keep numbers, including zero, when they are set', () => {
    expect(toQueryParams({ page: 0, pageSize: 20 })).toEqual({ page: 0, pageSize: 20 });
  });

  it('should leave out null, undefined and empty strings when the filter is not set', () => {
    expect(toQueryParams({ search: '', difficulty: null, sortBy: undefined })).toEqual({});
  });

  it('should send true flags and leave out false ones when filtering by flag', () => {
    expect(toQueryParams({ favorites: true, fullMatchOnly: false })).toEqual({ favorites: true });
  });

  it('should join lists with commas and leave out empty lists when filtering by tags', () => {
    expect(toQueryParams({ tags: ['quick', 'vegan'] })).toEqual({ tags: 'quick,vegan' });
    expect(toQueryParams({ tags: [] })).toEqual({});
  });
});
