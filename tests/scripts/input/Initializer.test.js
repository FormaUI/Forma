import { describe, it, expect, vi, afterEach } from 'vitest';

vi.mock('#input/InputRouter.js', () => ({
    install: () => {
        throw new Error('The router failed to install.');
    },
}));

describe('The input initializer', () => {
    afterEach(() => vi.restoreAllMocks());

    it('reports a router it couldn\'t install and lets Blazor start', async () => {
        // Arrange
        const reported = vi.spyOn(console, 'error').mockImplementation(() => {});

        // Act
        const initializer = await import('../../../src/Framework/Forma.Framework.Input.Interop/wwwroot/formaui-net.Framework.Input.Interop.lib.module.js');
        await initializer.beforeWebStart();

        // Assert
        expect(reported).toHaveBeenCalledWith(expect.stringContaining('input router'), expect.any(Error));
    });
});
