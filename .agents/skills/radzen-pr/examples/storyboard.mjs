// The fix of PR #2849, recorded with the app template as it is.
export default {
  name: 'dropdown-multiple-filter',
  title: 'Multiple DropDown keeps its selection while filtering',
  themes: ['standard-dark', 'standard'],
  takes: [
    { id: 'before', url: 'http://localhost:5301/', label: 'Radzen.Blazor 13.4.1', tone: 'bad' },
    { id: 'after', url: 'http://localhost:5302/', label: 'With the fix', tone: 'good' },
  ],
  // The same steps run in every take, so the viewer compares like with like.
  async run(s, { take }) {
    const item = text => s.page.locator('.rz-multiselect-panel:visible li', { hasText: text });
    await s.step('Select Apple', async () => {
      await s.click('#fruit');
      await s.click(item('Apple'));
    });
    await s.step('Filter for "ch" and select Cherry', async () => {
      await s.type('.rz-multiselect-panel:visible input[type=text]', 'ch');
      await item('Banana').waitFor({ state: 'hidden' });
      await s.click(item('Cherry'));
    });
    const fixed = take.id === 'after';
    await s.step(fixed ? 'Both values stay selected' : 'The selection is lost', async () => {
      await s.press('Escape');
      await s.expect('#state', `Bound value: ${fixed ? '[apple, cherry]' : '[]'}`, { exact: true });
      await s.highlight('#state', fixed ? '[apple, cherry]' : 'Expected [apple, cherry]', { tone: take.tone });
    }, 3.5);
  },
};
