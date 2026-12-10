window.blis = {
    getItem: (k) => localStorage.getItem(k),
    setItem: (k, v) => localStorage.setItem(k, v),
    submitForm: (id) => document.getElementById(id)?.submit(),
    downloadFile: async (fileName, contentType, streamRef) => {
        const buffer = await streamRef.arrayBuffer();
        const blob = new Blob([buffer], { type: contentType });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url; a.download = fileName ?? 'download';
        document.body.appendChild(a); a.click(); a.remove();
        URL.revokeObjectURL(url);
    }
};
